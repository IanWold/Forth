\ Output: Hello, Ada Lovelace
\ Output: [it's $HOME; "quoted" & `x`]
\ Output: [unset]
S" Ada Lovelace" S" GREETING_NAME" SETENV
S" echo Hello, $GREETING_NAME" SYSTEM
: BRACKETED ( addr u -- )  SH-QUOTE S" printf '[%%s]\n' %s" FORMAT SYSTEM ;
S\" it's $HOME; \"quoted\" & `x`" BRACKETED
S" " S" GREETING_NAME" SETENV
S" echo [${GREETING_NAME-unset}]" SYSTEM
