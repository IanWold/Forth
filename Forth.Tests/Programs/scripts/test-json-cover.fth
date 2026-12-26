\ Command line: ians-forth --test --cover --json test-json-cover.fth
REQUIRE covered/gauge.fth
T{ 254 RAINFALL -> 10 }T
T{ LOGBOOK 0<> -> TRUE }T
\ Output: {"format":1,"release":null,"tests":[{"file":"test-json-cover.fth","line":3,"column":1,"label":null,"kind":"T{","result":"passed","problem":null,"expected":"10","actual":"10","seed":null},{"file":"test-json-cover.fth","line":4,"column":1,"label":null,"kind":"T{","result":"passed","problem":null,"expected":"-1","actual":"-1","seed":null}],"totals":{"passed":2,"failed":0},"leaks":[{"file":"test-json-cover.fth","memory":1,"files":0,"places":[{"file":"test-json-cover.fth","line":4,"word":"LOGBOOK","task":null}]}],"coverage":{"definitions":3,"ran":2,"missed":[{"file":"covered/gauge.fth","line":2,"name":"SNOWFALL"}]},"output":"","diagnostics":[]}
