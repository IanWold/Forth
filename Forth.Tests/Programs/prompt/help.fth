INCLUDE ../tester.fth

TESTING HELP keeps every stack group of a definition typed at the prompt

: HELPS? ( addr1 u1 addr2 u2 -- flag )  2SWAP ['] EVALUATE >STRING-EXECUTE 2SWAP SEARCH NIP NIP ;

: SCALE ( n1 -- n2 ) ( F: r1 -- r2 )  2* FDUP F+ ;
\G Doubles a reading and its float.
: OFFSET ( F: r1 -- r2 ) ( n -- )  DROP 1E F+ ;
\G Drops a count and adds one to a reading.
: STASH ( n -- n ) ( R: -- )  DUP >R DROP R> ;

T{ S" HELP SCALE" S\" SCALE ( n1 -- n2 ) ( F: r1 -- r2 )\n\nDoubles a reading and its float.\n\nIts stack comment agrees with its code." HELPS? -> TRUE }T
T{ S" HELP OFFSET" S\" OFFSET ( F: r1 -- r2 ) ( n -- )\n\nDrops a count and adds one to a reading.\n\nIts stack comment agrees with its code." HELPS? -> TRUE }T
T{ S" HELP STASH" S" Its stack comment agrees with its code, but its R: group couldn't be checked." HELPS? -> TRUE }T

CR .( End of prompt HELP tests) CR
