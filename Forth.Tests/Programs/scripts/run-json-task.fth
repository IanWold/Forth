\ Command line: ians-forth --json run-json-task.fth
TASK SAMPLER  SAMPLER CONSTRUCT
: SAMPLE ( -- )  1 0 / DROP ;
' SAMPLE SAMPLER START-TASK  PAUSE
.( After the task) CR
\ Output: {"format":1,"release":null,"output":"After the task\n","diagnostics":[{"code":-10,"severity":"error","file":"run-json-task.fth","line":4,"column":30,"message":"/: Division by zero.","trace":[{"kind":"word","name":"SAMPLE","file":"run-json-task.fth","line":3,"column":22,"times":1},{"kind":"task","name":"SAMPLER","file":null,"line":null,"column":null,"times":1}]}]}
\ Exit code: 1
