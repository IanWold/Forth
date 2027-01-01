\ Command line: ians-forth --test --json test-json-bigs.fth
: POWER-OF-TWO ( u -- ) ( B: -- b )  BIG 2 B** ;
: HUGE ( B: -- b )  64 POWER-OF-TWO ;
: FITS? ( -- flag ) ( B: b -- )  BIG 1 63 BLSHIFT B< ;
T{ HUGE BDUP -> BIG 18446744073709551616 }T
42 SEED!
1 ' HUGE ' FITS? FOR-ALL
\ Output: {"format":1,"release":null,"tests":[{"file":"test-json-bigs.fth","line":5,"column":1,"label":null,"kind":"t{","result":"failed","problem":"WRONG NUMBER OF BIG-INTEGER RESULTS","expected":"B: 18446744073709551616","actual":"B: 18446744073709551616 18446744073709551616","seed":null},{"file":"test-json-bigs.fth","line":7,"column":18,"label":null,"kind":"for-all","result":"failed","problem":"Run 1 of 1 failed with B: 18446744073709551616.","expected":null,"actual":"B: 18446744073709551616","seed":"42"}],"totals":{"passed":0,"failed":2},"leaks":[],"coverage":null,"output":"","diagnostics":[]}
\ Exit code: 1
