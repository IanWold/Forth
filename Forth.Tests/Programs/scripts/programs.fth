\ Output: [it's "$HOME" & `x`; *]
\ Output: [Wörld 😀] []
\ Output: apple
\ Output: pear
\ Output: Kept: Oops
\ Error: Shown
S" printf" S" [%s]\n" S\" it's \"$HOME\" & `x`; *" 3 RUN TYPE
S" printf" S" [%s] [%s]\n" S" Wörld 😀" S" " 4 RUN TYPE
S\" pear\napple\n" S" sort" 1 RUN-WITH TYPE
S" sh" S" -c" S" echo Shown >&2" 3 RUN 2DROP
S" sh" S" -c" S" echo Oops >&2" 3 RUN-ERRORS ." Kept: " TYPE 2DROP
