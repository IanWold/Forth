\ Command line: ians-forth -e 'ALSO JSON STDIN SLURP-FID 2DUP S>JSON -ROT DROP FREE THROW' -e ': .NAMES ( j -- )  DUP S" users" JSON-COUNT 0 ?DO  DUP I S" users[%d].name" FORMAT JSON$@ TYPE CR  LOOP DROP ;  .NAMES'
\ Input: {"users": [{"name": "Ada"},
\ Input:            {"name": "Grace"}]}
\ Output: Ada
\ Output: Grace
