#!/usr/bin/env python3
"""Read credentials from an approved environment variable/file or stdin; never log them."""
import os
from pathlib import Path
import sys
import urllib.error
import urllib.request


def get_token():
    file_name = os.environ.get("HERETICAL_GITHUB_TOKEN_FILE")
    if file_name:
        token = Path(file_name).read_text(encoding="utf-8").strip()
    elif os.environ.get("HERETICAL_GITHUB_TOKEN"):
        token = os.environ["HERETICAL_GITHUB_TOKEN"].strip()
    elif not sys.stdin.isatty():
        token = sys.stdin.read().strip()
    else:
        token = ""
    if not token:
        raise RuntimeError(
            "Provide a PAT via HERETICAL_GITHUB_TOKEN, HERETICAL_GITHUB_TOKEN_FILE, or stdin; never in tracked files"
        )
    if any(character.isspace() for character in token):
        raise RuntimeError("Token input must contain exactly one token with no additional content")
    return token


def request_json(url, token, method="GET", data=None):
    headers = {
        "Authorization": f"Bearer {token}",
        "Accept": "application/vnd.github+json",
        "User-Agent": "Heretical-Framework-Release",
        "X-GitHub-Api-Version": "2022-11-28",
    }
    if data is not None:
        headers["Content-Type"] = "application/json"
    body = None if data is None else __import__("json").dumps(data).encode()
    request = urllib.request.Request(url, data=body, method=method, headers=headers)
    with urllib.request.urlopen(request, timeout=45) as response:
        if response.status == 204:
            return None
        return __import__("json").load(response)
