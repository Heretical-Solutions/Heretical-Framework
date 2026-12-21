parser grammar DiligentLangParser;

options { tokenVocab = DiligentLangLexer; }

// ── Program ─────────────────────────────────────────────────────────────────

program
    : statement* EOF
    ;

statement
    : localDecl
    | globalDecl
    | functionDecl
    | eventDecl
    | onHandler
    | objectDecl
    | ifStatement
    | whileStatement
    | forNumeric
    | forEach
    | repeatStatement
    | doBlock
    | returnStatement
    | breakStatement
    | emitStatement
    | waitStatement
    | yieldStatement
    | processStatement
    | assignStatement
    | expressionStatement
    | SEMI
    ;

// ── Declarations ────────────────────────────────────────────────────────────

localDecl
    : LOCAL IDENT (COLON typeName)? (ASSIGN expression)?
    ;

globalDecl
    : GLOBAL IDENT (COLON typeName)? (ASSIGN expression)?
    ;

typeName
    : IDENT
    ;

functionDecl
    : (LOCAL)? (ASYNC)? FUNCTION IDENT LPAREN parameterList? RPAREN block END
    ;

parameterList
    : IDENT (COMMA IDENT)*
    ;

eventDecl
    : (GLOBAL)? EVENT qualifiedName (COMMA qualifiedName)*
    ;

objectDecl
    : OBJECT IDENT fieldDecl* END
    ;

fieldDecl
    : IDENT COLON typeName (ASSIGN expression)?
    ;

// ── Event handlers ──────────────────────────────────────────────────────────

onHandler
    : ON qualifiedName DO block END
    ;

// ── Control flow ────────────────────────────────────────────────────────────

block
    : statement*
    ;

ifStatement
    : IF expression THEN block elseifClause* elseClause? END
    ;

elseifClause
    : ELSEIF expression THEN block
    ;

elseClause
    : ELSE block
    ;

whileStatement
    : WHILE expression DO block END
    ;

forNumeric
    : FOR IDENT ASSIGN expression COMMA expression (COMMA expression)? DO block END
    ;

forEach
    : FOR IDENT IN expression DO block END
    ;

repeatStatement
    : REPEAT block UNTIL expression
    ;

doBlock
    : DO block END
    ;

returnStatement
    : RETURN expression?
    ;

breakStatement
    : BREAK
    ;

// ── Async / events / processes ──────────────────────────────────────────────

emitStatement
    : EMIT qualifiedName callArgs?
    ;

waitStatement
    : WAIT expression
    | WAITMS expression
    ;

yieldStatement
    : YIELD
    ;

processStatement
    : PSTART expression                         # pstartStmt
    | PPAUSE expression                         # ppauseStmt
    | PRESUME expression                        # presumeStmt
    | PSTOP expression                          # pstopStmt
    | PSTEP expression COMMA expression         # pstepStmt
    | PSET expression COMMA expression COMMA expression  # psetStmt
    ;

// ── Assignments & expression statements ─────────────────────────────────────

assignStatement
    : postfixExpression ASSIGN expression
    ;

expressionStatement
    : expression
    ;

// ── Expressions (precedence low → high) ─────────────────────────────────────

expression
    : orExpression
    ;

orExpression
    : andExpression (OR andExpression)*
    ;

andExpression
    : equalityExpression (AND equalityExpression)*
    ;

equalityExpression
    : relationalExpression ((EQ | NE) relationalExpression)*
    ;

relationalExpression
    : concatExpression ((LT | LE | GT | GE) concatExpression)*
    ;

concatExpression
    : additiveExpression (CONCAT additiveExpression)*
    ;

additiveExpression
    : multiplicativeExpression ((PLUS | MINUS) multiplicativeExpression)*
    ;

multiplicativeExpression
    : unaryExpression ((STAR | SLASH | IDIV | PERC) unaryExpression)*
    ;

unaryExpression
    : (MINUS | NOT) unaryExpression
    | powerExpression
    ;

// right-associative
powerExpression
    : postfixExpression (CARET unaryExpression)?
    ;

postfixExpression
    : primaryExpression (DOT IDENT | callArgs)*
    ;

primaryExpression
    : literal
    | IDENT
    | LPAREN expression RPAREN
    | AWAIT postfixExpression
    | SPAWN expression
    ;

callArgs
    : LPAREN (expression (COMMA expression)*)? RPAREN
    ;

qualifiedName
    : IDENT (DOT IDENT)*
    ;

// ── Literals ────────────────────────────────────────────────────────────────

literal
    : INT
    | LONG
    | FLOAT
    | STRING
    | TRUE
    | FALSE
    | NULL
    ;
