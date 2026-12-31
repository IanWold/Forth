REQUIRE tester.fth

TESTING [: ;]

: TWICE ( x xt -- x )  DUP >R EXECUTE R> EXECUTE ;

T{ : Q1 [: 1 ;] ; Q1 EXECUTE -> 1 }T
T{ : Q2 0 [: 1+ ;] TWICE ; Q2 -> 2 }T
T{ : Q3 [: ;] ; Q3 EXECUTE -> }T
T{ : Q4 [: 5 ;] [: 6 ;] ; Q4 EXECUTE SWAP EXECUTE -> 6 5 }T
T{ : Q5 [: 1 ;] [: 1 ;] ; Q5 = -> FALSE }T
T{ :NONAME [: 7 ;] ; EXECUTE EXECUTE -> 7 }T

TESTING NESTED QUOTATIONS

T{ : Q6 [: [: 3 ;] EXECUTE 4 ;] EXECUTE ; Q6 -> 3 4 }T
T{ : Q7 [: [: [: 8 ;] ;] ;] ; Q7 EXECUTE EXECUTE EXECUTE -> 8 }T

TESTING CONTROL FLOW AROUND AND INSIDE QUOTATIONS

T{ : Q8 IF [: 1 ;] ELSE [: 2 ;] THEN EXECUTE ; TRUE Q8 FALSE Q8 -> 1 2 }T
T{ : Q9 [: IF 10 ELSE 20 THEN ;] EXECUTE ; TRUE Q9 FALSE Q9 -> 10 20 }T
T{ : Q10 [: 0 BEGIN 1+ DUP 3 = UNTIL ;] EXECUTE ; Q10 -> 3 }T
T{ : Q11 [: 1 EXIT 2 ;] EXECUTE 3 ; Q11 -> 1 3 }T
T{ : Q12 [: DUP 0> IF DUP 1- RECURSE * ELSE DROP 1 THEN ;] ; 5 Q12 EXECUTE -> 120 }T

TESTING LOOPS AND LOCALS IN QUOTATIONS

T{ : Q13 [: 3 0 DO I LOOP ;] EXECUTE ; Q13 -> 0 1 2 }T
T{ : Q14 2 0 DO [: 2 0 DO I LOOP ;] EXECUTE I LOOP ; Q14 -> 0 1 0 0 1 1 }T
T{ : Q15 [: 5 0 DO I DUP 2 = IF LEAVE THEN DROP LOOP ;] EXECUTE ; Q15 -> 2 }T
T{ : Q16 {: a :} [: {: b :} b b * ;] a SWAP EXECUTE a + ; 5 Q16 -> 30 }T
T{ : Q17 {: a b :} [: {: c :} c 1+ ;] a SWAP EXECUTE b + ; 1 10 Q17 -> 12 }T
T{ : Q18 3 0 DO I [: {: n :} n n * ;] EXECUTE LOOP ; Q18 -> 0 1 4 }T

TESTING QUOTATIONS WITH CATCH

T{ : Q19 [: / ;] CATCH ; 10 2 Q19 -> 5 0 }T
T{ 10 0 Q19 >R 2DROP R> -> -10 }T
T{ : Q20 [: 99 THROW ;] CATCH ; Q20 -> 99 }T

TESTING QUOTATIONS OVER SEVERAL LINES

: Q21
    [: 1
        2 + ;]
    EXECUTE ;

T{ Q21 -> 3 }T
T{ : Q22 [: S" text" ;] EXECUTE ; Q22 S" text" STR= -> TRUE }T

CR .( End of quotation tests) CR
