\ Command line: ians-forth --test --json test-json.fth
: READING ( -- n )  21 ;
: SAMPLES ( -- n1 n2 )  1000 CHOOSE 1000 CHOOSE ;
: CALM? ( n1 n2 -- flag )  + 1500 < ;

TESTING température "outside" \ ✓
T{ READING -> 21 }T
T{ READING 2* -> 41 }T
T{ READING -> 21 0 }T
T{ 1.5E 2E F* -> 3E }T
T{ S" wind" NIP -> 4 }T  T{ 5 >R R> -> 5 }T
T{ READING
    -> 21 }T
.( {"format":2,"tests":[]} "quoted" \ back) CR
42 TO SEED
100 ' SAMPLES ' CALM? FOR-ALL
T{ READING 0 / -> 0 }T
T{ READING -> 21 }T
\ Output: {"format":1,"release":null,"tests":[{"file":"test-json.fth","line":7,"column":1,"label":"température \"outside\" \\ ✓","kind":"T{","result":"passed","problem":null,"expected":"21","actual":"21","seed":null},{"file":"test-json.fth","line":8,"column":1,"label":"température \"outside\" \\ ✓","kind":"T{","result":"failed","problem":"INCORRECT RESULT","expected":"41","actual":"42","seed":null},{"file":"test-json.fth","line":9,"column":1,"label":"température \"outside\" \\ ✓","kind":"T{","result":"failed","problem":"WRONG NUMBER OF RESULTS","expected":"21 0","actual":"21","seed":null},{"file":"test-json.fth","line":10,"column":1,"label":"température \"outside\" \\ ✓","kind":"T{","result":"passed","problem":null,"expected":"F: 3.","actual":"F: 3.","seed":null},{"file":"test-json.fth","line":11,"column":1,"label":"température \"outside\" \\ ✓","kind":"T{","result":"passed","problem":null,"expected":"4","actual":"4","seed":null},{"file":"test-json.fth","line":11,"column":26,"label":"température \"outside\" \\ ✓","kind":"T{","result":"passed","problem":null,"expected":"5","actual":"5","seed":null},{"file":"test-json.fth","line":12,"column":1,"label":"température \"outside\" \\ ✓","kind":"T{","result":"passed","problem":null,"expected":"21","actual":"21","seed":null},{"file":"test-json.fth","line":16,"column":23,"label":"température \"outside\" \\ ✓","kind":"FOR-ALL","result":"failed","problem":"Run 14 of 100 failed with 741 785.","expected":null,"actual":"741 785","seed":"1270680123050334796"},{"file":"test-json.fth","line":17,"column":1,"label":"température \"outside\" \\ ✓","kind":"T{","result":"threw","problem":"/: Division by zero.","expected":null,"actual":null,"seed":null}],"totals":{"passed":5,"failed":4},"leaks":[],"coverage":null,"output":"{\"format\":2,\"tests\":[]} \"quoted\" \\ back\n","diagnostics":[{"code":-10,"severity":"error","file":"test-json.fth","line":17,"column":14,"message":"/: Division by zero.","trace":[]}]}
\ Exit code: 1
