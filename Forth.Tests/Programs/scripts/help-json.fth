\ Command line: ians-forth --help json-null
\ Output: JSON-NULL ( -- n )
\ Output:
\ Output: Leaves the number that JSON-TYPE gives for null, which is 1.
\ Output:
\ Output:     S" [null]" S>JSON S" [0]" JSON-TYPE JSON-NULL = .  \ -1
\ Output:
\ Output: JSON-NULL is in the JSON word list, so type ALSO JSON before using it.
\ Output: It isn't part of the Forth 2012 standard, so other Forths may not have it.
\ Output:
\ Output: See also: JSON-TYPE
