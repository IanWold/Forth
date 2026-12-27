\ Command line: ians-forth --mcp
\ Input: {"jsonrpc":"2.0","id":1,"method":"tools/list"}
\ Input: {"jsonrpc":"2.0","id":2,"method":"ping"}
\ Input: {"jsonrpc":"2.0","id":3,"method":"tools/list","params":{"_meta":{"io.modelcontextprotocol/protocolVersion":"2025-11-25","io.modelcontextprotocol/clientCapabilities":{}}}}
\ Input: {"jsonrpc":"2.0","id":4,"method":"initialize","params":{"protocolVersion":"1900-01-01","capabilities":{},"clientInfo":{"name":"editor","version":"1.0"}}}
\ Input: {"jsonrpc":"2.0","method":"notifications/initialized"}
\ Input: {"jsonrpc":"2.0","id":5,"method":"ping"}
\ Input: {"jsonrpc":"2.0","id":6,"method":"tools/call","params":{"name":"run_code","arguments":{"code":"6 ."}}}
\ Input: {"jsonrpc":"2.0","id":7,"method":"server/discover"}
\ Input: {"jsonrpc":"2.0","id":8,"method":"tools/call","params":{"name":"run_code","arguments":{"code":"8 ."},"_meta":{"io.modelcontextprotocol/protocolVersion":"2026-07-28","io.modelcontextprotocol/clientCapabilities":{}}}}
\ Input: {"jsonrpc":"2.0","id":9,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"editor","version":"1.0"}}}
\ Output: {"jsonrpc":"2.0","id":1,"error":{"code":-32602,"message":"Requires io.modelcontextprotocol/protocolVersion in params._meta, or an initialize request first."}}
\ Output: {"jsonrpc":"2.0","id":2,"result":{}}
\ Output: {"jsonrpc":"2.0","id":3,"error":{"code":-32022,"message":"Unsupported protocol version 2025-11-25. Ian's Forth speaks 2026-07-28, or 2025-11-25 and 2025-06-18 after initialize.","data":{"supported":["2026-07-28"],"requested":"2025-11-25"}}}
\ Output: {"jsonrpc":"2.0","id":4,"result":{"protocolVersion":"2025-11-25","capabilities":{"tools":{}},"serverInfo":{"name":"ians-forth","title":"Ian's Forth","version":""},"instructions":"These tools are Ian's Forth's own command line, and each gives the JSON document that ians-forth --json gives for the same command. Look a word up with search_words or describe_word before using it, since Ian's Forth isn't Gforth, and a name from another Forth may be missing or mean something else here. search_words, describe_word, list_words and check_files read without running anything. run_tests and run_code run code with your authority, each in a fresh ians-forth. Paths are absolute or relative to the folder the server started in."}}
\ Output: {"jsonrpc":"2.0","id":5,"result":{}}
\ Output: {"jsonrpc":"2.0","id":6,"result":{"content":[{"type":"text","text":"{\"format\":1,\"release\":null,\"output\":\"6 \",\"diagnostics\":[]}"}],"structuredContent":{"format":1,"release":null,"output":"6 ","diagnostics":[]},"isError":false}}
\ Output: {"jsonrpc":"2.0","id":7,"error":{"code":-32601,"message":"Unknown method server/discover."}}
\ Output: {"jsonrpc":"2.0","id":8,"result":{"resultType":"complete","content":[{"type":"text","text":"{\"format\":1,\"release\":null,\"output\":\"8 \",\"diagnostics\":[]}"}],"structuredContent":{"format":1,"release":null,"output":"8 ","diagnostics":[]},"isError":false,"_meta":{"io.modelcontextprotocol/serverInfo":{"name":"ians-forth","title":"Ian's Forth","version":""}}}}
\ Output: {"jsonrpc":"2.0","id":9,"result":{"protocolVersion":"2025-06-18","capabilities":{"tools":{}},"serverInfo":{"name":"ians-forth","title":"Ian's Forth","version":""},"instructions":"These tools are Ian's Forth's own command line, and each gives the JSON document that ians-forth --json gives for the same command. Look a word up with search_words or describe_word before using it, since Ian's Forth isn't Gforth, and a name from another Forth may be missing or mean something else here. search_words, describe_word, list_words and check_files read without running anything. run_tests and run_code run code with your authority, each in a fresh ians-forth. Paths are absolute or relative to the folder the server started in."}}
