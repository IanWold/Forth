\ Command line: ians-forth --json run-json.fth
: "MEAN" ( n1 n2 -- n )  + 0 / ;
: >KELVIN ( c1 c2 -- k )  "MEAN" 273 + ;
: SPARE ( n -- )  DROP 1 2 ;
.( {"format":2,"output":"fake"}) 7 EMIT 27 EMIT 9 EMIT .( é ☀) CR
S" 10 20 >KELVIN ." EVALUATE
\ Output: {"format":1,"release":null,"output":"{\"format\":2,\"output\":\"fake\"}\u0007\u001b\té ☀\n","diagnostics":[{"code":"stack-comment","severity":"warning","file":"run-json.fth","line":4,"column":1,"message":"SPARE says ( n -- ) but leaves 2 items.","trace":[]},{"code":-10,"severity":"error","file":"run-json.fth","line":6,"column":21,"message":"/: Division by zero.","trace":[{"kind":"word","name":"\"MEAN\"","file":"run-json.fth","line":2,"column":30,"times":1},{"kind":"word","name":">KELVIN","file":"run-json.fth","line":3,"column":27,"times":1},{"kind":"built-in","name":"EVALUATE","file":null,"line":null,"column":null,"times":1}]}]}
\ Exit code: 1
