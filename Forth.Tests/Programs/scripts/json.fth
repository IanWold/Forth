\ Command line: ians-forth -e 'ALSO JSON STDIN SLURP-FID 2DUP S>JSON -ROT DROP FREE THROW' -e ': .NAMES ( j -- )  S" users" 2 PICK JSON-COUNT 0 ?DO  I S" users[%d].name" FORMAT 2 PICK JSON$@ TYPE CR  LOOP DROP ;  .NAMES'
\ Input: {"users": [{"name": "Ada"},
\ Input:            {"name": "Grace"}]}
\ Output: Ada
\ Output: Grace
