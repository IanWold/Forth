\ Command line: ians-forth --json trace-included.fth
\ Output: {"format":1,"release":null,"output":"Loading\n","diagnostics":[{"code":-10,"severity":"error","file":"traced/loads.fth","line":2,"column":3,"message":"/: Division by zero.","trace":[{"kind":"word","name":"RATIO","file":"traced/shapes.fth","line":1,"column":23,"times":1},{"kind":"word","name":"SIDES","file":"traced/shapes.fth","line":2,"column":21,"times":1},{"kind":"include","name":null,"file":"trace-included.fth","line":2,"column":1,"times":1}]}]}
\ Exit code: 1
