lexer grammar DiligentLangLexer;

// ── Keywords ────────────────────────────────────────────────────────────────

LOCAL    : 'local';
GLOBAL   : 'global';
FUNCTION : 'function';
ASYNC    : 'async';
AWAIT    : 'await';
EVENT    : 'event';
ON       : 'on';
EMIT     : 'emit';
END      : 'end';
IF       : 'if';
THEN     : 'then';
ELSE     : 'else';
ELSEIF   : 'elseif';
WHILE    : 'while';
DO       : 'do';
FOR      : 'for';
IN       : 'in';
REPEAT   : 'repeat';
UNTIL    : 'until';
BREAK    : 'break';
RETURN   : 'return';
YIELD    : 'yield';
WAIT     : 'wait';
WAITMS   : 'waitms';
SPAWN    : 'spawn';
PSTART   : 'pstart';
PPAUSE   : 'ppause';
PRESUME  : 'presume';
PSTOP    : 'pstop';
PSTEP    : 'pstep';
PSTATUS  : 'pstatus';
PSET     : 'pset';
PGET     : 'pget';
OBJECT   : 'object';
TRUE     : 'true';
FALSE    : 'false';
NULL     : 'null';
AND      : 'and';
OR       : 'or';
NOT      : 'not';

// ── Literals ────────────────────────────────────────────────────────────────

LONG    : DIGIT+ [lL];
FLOAT   : DIGIT+ '.' DIGIT* ([eE] [+-]? DIGIT+)? [fF]?
        | DIGIT+ [eE] [+-]? DIGIT+ [fF]?
        | '.' DIGIT+ ([eE] [+-]? DIGIT+)? [fF]?
        | DIGIT+ [fF];
INT     : DIGIT+;
STRING  : '"' ('\\' . | ~["\\\r\n])* '"';

// ── Operators & punctuation ─────────────────────────────────────────────────

EQ     : '==';
NE     : '~=';
LE     : '<=';
GE     : '>=';
LT     : '<';
GT     : '>';
ASSIGN : '=';
PLUS   : '+';
MINUS  : '-';
STAR   : '*';
SLASH  : '/';
IDIV   : '//';
PERC   : '%';
CARET  : '^';
CONCAT : '..';
DOT    : '.';
COMMA  : ',';
COLON  : ':';
SEMI   : ';';
LPAREN : '(';
RPAREN : ')';

// ── Identifiers / whitespace ────────────────────────────────────────────────

IDENT : [a-zA-Z_] [a-zA-Z0-9_]*;

NEWLINE : [\r\n]+ -> channel(HIDDEN);
WS      : [ \t]+   -> channel(HIDDEN);

COMMENT       : '--' ~[\r\n]*               -> channel(HIDDEN);
BLOCK_COMMENT : '--[[' .*? ']]'             -> channel(HIDDEN);

fragment DIGIT : [0-9];
