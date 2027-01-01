#!/usr/bin/env python3
"""Exact test/check for Woodpecker compile-time `${...}` substitution grammar.

Faithful Python (bytes buffer) port of `github.com/drone/envsubst` v1.0.3 Scanner
+ Parser AST grammar, matching Woodpecker `metadata.EnvVarSubst` (`environ` values
only substituting replacements happen — all checks run purely in `_accept()`).

Usage:
  python3 eng/check-woodpecker-substitution.py               # scans .woodpecker/**/*.yaml & *.yml
  python3 eng/check-woodpecker-substitution.py <file> ...    # checks explicit files
"""
from __future__ import annotations

import sys
import unicodedata
from pathlib import Path

sys.dont_write_bytecode = True

T_ILLEGAL = 0
T_EOF = 1
T_IDENT = 2
T_LBRACK = 3
T_RBRACK = 4
T_QUOTE = 5

M_IDENT = 1 << 0
M_LBRACK = 1 << 1
M_RBRACK = 1 << 2
M_ESC = 1 << 3

EofChar = "\x00"


class ParseFailure(Exception):
    pass


def _decode_utf8_runes(raw: bytes, pos: int):
    b0 = raw[pos]
    if b0 < 0x80:
        return chr(b0), 1
    expected = 0
    if (b0 & 0xE0) == 0xC0:
        expected = 2
    elif (b0 & 0xF0) == 0xE0:
        expected = 3
    elif (b0 & 0xF8) == 0xF0:
        expected = 4
    if expected and pos + expected <= len(raw):
        try:
            s = raw[pos:pos + expected].decode("utf-8")
            if s:
                return s[0], expected
        except UnicodeDecodeError:
            pass
    return "\ufffd", 1


def _is_unicode_letter_or_digit(r: str) -> bool:
    if not r or r == EofChar:
        return False
    try:
        cat = unicodedata.category(r)
        return cat.startswith("L") or cat == "Nd" or r == "_"
    except Exception:
        return False


# Go accept function equivalents with exact parameter semantic (`r` rune + string byte offset `i`).
def accept_rune(_r, _i): return True
def accept_ident(r, _i): return _is_unicode_letter_or_digit(r)
def accept_colon(r, _i): return r == ":"
def accept_hash_once(r, i): return r == "#" and i == 1
def accept_none(_r, _i): return False
def accept_not_closing(r, _i): return r != "}"
def accept_hash_func(r, i): return r == "#" and i < 3
def accept_percent_func(r, i): return r == "%" and i < 3

def accept_default_func(r, i):
    return (i == 1 and r == ":") or (i == 2 and r in ("=", "-", "?", "+"))

def accept_replace_func(r, i):
    return (i == 1 and r == "/") or (i == 2 and r in ("/", "#", "%"))

def accept_equal_once(r, i): return i == 1 and r == "="
def accept_colon_once(r, i): return i == 1 and r == ":"
def reject_colon_close(r, _i): return r != ":" and r != "}"
def accept_slash(r, _i): return r == "/"
def accept_not_slash(r, _i): return r != "/"
def accept_casing_func(r, i): return r in (",", "^") and i < 3


class Scanner:
    def __init__(self):
        self.buf = b""
        self.pos = 0
        self.start = 0
        self.width = 0
        self.mode = 0
        self.accept_fn = accept_rune

    def init_buf(self, byte_buf: bytes):
        self.buf = bytearray(byte_buf)
        self.pos = 0
        self.start = 0
        self.width = 0
        self.mode = 0
        self.accept_fn = accept_rune

    def read_rune(self) -> str:
        if self.pos >= len(self.buf):
            self.width = 0
            return EofChar
        ch, w = _decode_utf8_runes(bytes(self.buf), self.pos)
        self.width = w
        self.pos += w
        return ch

    def unread(self):
        self.pos -= self.width

    def skip(self):
        self.buf = self.buf[: self.pos - 1] + self.buf[self.pos:]

    def peek(self) -> str:
        r = self.read_rune()
        self.unread()
        return r

    def token_text(self) -> str:
        return bytes(self.buf[self.start: self.pos]).decode("utf-8", errors="replace")

    def is_lbrk(self, r: str) -> bool:
        if not (self.mode & M_LBRACK):
            return False
        if r == "$":
            if self.read_rune() == "{":
                return True
            self.unread()
        return False

    def is_rbrk(self, r: str) -> bool:
        if not (self.mode & M_RBRACK):
            return False
        return r == "}"

    def is_escaped(self, r: str) -> bool:
        if not (self.mode & M_ESC):
            return False
        if r == "$" and self.peek() == "$":
            return True
        if r != "\\":
            return False
        return self.peek() in ("/", "\\")

    def is_ident(self, r: str) -> bool:
        if not (self.mode & M_IDENT):
            return False
        if self.is_escaped(r):
            self.skip()
        elif not self.accept_fn(r, self.pos - self.start):
            return False

        while True:
            r2 = self.read_rune()
            if r2 == EofChar:
                self.unread()
                break
            if self.is_lbrk(r2):
                self.unread()
                self.unread()
                break
            if self.is_escaped(r2):
                self.skip()
                continue
            if not self.accept_fn(r2, self.pos - self.start):
                self.unread()
                break
        return True

    def scan(self) -> int:
        self.start = self.pos
        r = self.read_rune()
        if r == EofChar:
            return T_EOF
        if self.is_lbrk(r):
            return T_LBRACK
        if self.is_rbrk(r):
            return T_RBRACK
        if self.is_ident(r):
            return T_IDENT
        return T_ILLEGAL


class Parser:
    def __init__(self):
        self.s = Scanner()

    def parse(self, byte_data: bytes) -> None:
        self.s.init_buf(byte_data)
        t = self.parse_any()
        if t is None:
            raise ParseFailure("parse failed")

    def parse_any(self):
        # Returns non-None Token Tuple sentinel or None on empty, Go empty pointer sentinel handled via string "empty".
        self.s.accept_fn = accept_rune
        self.s.mode = M_IDENT | M_LBRACK | M_ESC
        tok = self.s.scan()
        if tok == T_IDENT:
            left = self.s.token_text()
            right = self.parse_any()
            if right is None:
                return left
            return ("list", left, right)
        if tok == T_EOF:
            return None
        if tok == T_LBRACK:
            left = self.parse_func()
            right = self.parse_any()
            if right is None:
                return left
            return ("list", left, right)
        raise ParseFailure("bad substitution")

    def parse_func(self):
        # Go parseFunc calls self.parseLenFunc() when `peek() == '#'` (literal parameter name starting with '#')
        if self.s.peek() == "#":
            return self.parse_len_func()

        self.s.accept_fn = accept_ident
        self.s.mode = M_IDENT
        tok = self.s.scan()
        if tok != T_IDENT:
            raise ParseFailure("unable to parse variable name")
        name = self.s.token_text()

        pk = self.s.peek()
        if pk == ":":
            return self.parse_default_or_substr(name)
        if pk == "=":
            return self.parse_default_func(name)
        if pk in (",", "^"):
            return self.parse_casing_func(name)
        if pk == "/":
            return self.parse_replace_func(name)
        if pk == "#":
            return self.parse_remove_func(name, accept_hash_func)
        if pk == "%":
            return self.parse_remove_func(name, accept_percent_func)

        self.s.accept_fn = accept_ident
        self.s.mode = M_RBRACK
        if self.s.scan() != T_RBRACK:
            raise ParseFailure("missing closing brace")
        return ("func", name)

    def parse_param(self, accept_fn, mode_flag: int):
        self.s.accept_fn = accept_fn
        self.s.mode = mode_flag | M_LBRACK
        tok = self.s.scan()
        if tok == T_LBRACK:
            return self.parse_func()
        if tok in (T_IDENT, T_RBRACK):
            return self.s.token_text()
        raise ParseFailure("unable to parse parameter substitution in function")

    def consume_rbrack(self):
        self.s.mode = M_RBRACK
        if self.s.scan() != T_RBRACK:
            raise ParseFailure("bad substitution close brace")

    def parse_default_or_substr(self, name: str):
        self.s.read_rune()
        r = self.s.peek()
        self.s.unread()
        if r in ("=", "-", "?", "+"):
            return self.parse_default_func(name)
        return self.parse_substr_func(name)

    def parse_substr_func(self, name: str):
        self.s.accept_fn = accept_colon_once
        self.s.mode = M_IDENT
        if self.s.scan() != T_IDENT:
            raise ParseFailure("bad substitution substr")
        _ = self.parse_param(reject_colon_close, M_IDENT)
        self.s.accept_fn = accept_colon
        self.s.mode = M_IDENT | M_RBRACK
        tok = self.s.scan()
        if tok == T_RBRACK:
            return ("substr", name)
        if tok != T_IDENT:
            raise ParseFailure("bad substr second delimiter")
        _ = self.parse_param(accept_not_closing, M_IDENT)
        self.consume_rbrack()
        return ("substr", name)

    def parse_remove_func(self, name: str, accept_fn):
        self.s.accept_fn = accept_fn
        self.s.mode = M_IDENT
        if self.s.scan() != T_IDENT:
            raise ParseFailure("bad remove")
        _ = self.parse_param(accept_not_closing, M_IDENT)
        self.consume_rbrack()
        return ("remove", name)

    def parse_replace_func(self, name: str):
        self.s.accept_fn = accept_replace_func
        self.s.mode = M_IDENT
        if self.s.scan() != T_IDENT:
            raise ParseFailure("bad replace")
        _ = self.parse_param(accept_not_slash, M_IDENT | M_ESC)
        self.s.accept_fn = accept_slash
        self.s.mode = M_IDENT
        if self.s.scan() != T_IDENT:
            raise ParseFailure("bad replace delimiter")
        if self.s.peek() == "}":
            self.consume_rbrack()
            return ("replace", name)
        _ = self.parse_param(accept_not_closing, M_IDENT | M_ESC)
        self.consume_rbrack()
        return ("replace", name)

    def parse_default_func(self, name: str):
        self.s.accept_fn = accept_default_func
        if self.s.peek() == "=":
            self.s.accept_fn = accept_equal_once
        self.s.mode = M_IDENT
        if self.s.scan() != T_IDENT:
            raise ParseFailure("unable to parse default function")
        while True:
            if self.s.peek() == "}":
                self.consume_rbrack()
                return ("default", name)
            _ = self.parse_param(accept_not_closing, M_IDENT)

    def parse_casing_func(self, name: str):
        self.s.accept_fn = accept_casing_func
        self.s.mode = M_IDENT
        if self.s.scan() != T_IDENT:
            raise ParseFailure("bad casing function")
        self.consume_rbrack()
        return ("casing", name)

    def parse_len_func(self):
        self.s.accept_fn = accept_hash_once
        self.s.mode = M_IDENT
        if self.s.scan() != T_IDENT:
            raise ParseFailure("bad length function")
        self.s.accept_fn = accept_ident
        self.s.mode = M_IDENT
        if self.s.scan() != T_IDENT:
            raise ParseFailure("bad length variable")
        self.consume_rbrack()
        return ("len",)


def can_eval_substitution(text: str) -> bool:
    try:
        Parser().parse(text.encode("utf-8"))
        return True
    except Exception:
        return False


def check_substitution_error(text: str) -> tuple[bool, str]:
    try:
        Parser().parse(text.encode("utf-8"))
        return True, "OK"
    except Exception as error:
        return False, str(error) or "bad substitution"


def find_expr_errors_in_text(text: str) -> list[str]:
    """Return helpful `${...}` offending example snippets by scanning roughly for annotation in error log."""
    offenders = []
    import re as _re
    for m in _re.finditer(r"\$\{[^}\n]*\}", text):
        token_expr = m.group(0)
        # Evaluate just this segment inside bare `${}` while allowing outer surroundings with known syntactically matching context — test isolated token directly:
        ok_iso, msg_iso = check_substitution_error(token_expr)
        if not ok_iso:
            offenders.append(token_expr + " (" + msg_iso + ")")
    return offenders


def _files_default() -> list[Path]:
    root = Path.cwd() / ".woodpecker"
    if not root.is_dir():
        return []
    entries = list(root.rglob("*.yaml")) + list(root.rglob("*.yml"))
    return sorted({Path(p) for p in entries})


def main(argv: list[str] | None = None) -> int:
    import argparse

    parser = argparse.ArgumentParser(
        description="Validate `.woodpecker` workflow raw YAML against Drone `envsubst` compile-time syntax (the lexer run before Woodpecker's POSIX `/bin/sh` executes)."
    )
    parser.add_argument("files", nargs="*", help="Optional explicit .yaml/.yml files (default scans .woodpecker/**/*.yaml and *.yml).")
    args = parser.parse_args(argv)

    targets = [Path(p) for p in args.files] if args.files else _files_default()
    if not targets:
        parser.error("No `.woodpecker` workflow YAML files found (run from repo root or pass explicit files).")

    failures = []
    for f in targets:
        if not f.is_file():
            failures.append(f"{f}: file not found")
            continue
        raw = f.read_text(encoding="utf-8")
        ok, err_detail = check_substitution_error(raw)
        if not ok:
            details = find_expr_errors_in_text(raw)
            offenders_text = ", ".join(repr(x) for x in details[:8])
            failures.append(f"{f}: {err_detail}" + (f" (offending expressions: {offenders_text})" if offenders_text else " (check nested/multiline expressions)"))

    if failures:
        for msg in failures:
            print(f"FAIL: {msg}", file=sys.stderr)
        print(
            "error: one or more Woodpecker workflow files use expressions rejected by compile-time `drone/envsubst` "
            "before `/bin/sh` runs. Remove array `${NAME[@]}` / non-colon `${NAME+x}` forms and prefer unbraced `$VAR` "
            "or `set -- \"$@\" ...` positional args and `\"$@\"` execution (also run commands under POSIX `/bin/sh`, never bashisms).",
            file=sys.stderr,
        )
        return 1

    print(f"Checked {len(targets)} Woodpecker configuration file(s): all compile-time `envsubst` expressions are valid.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
