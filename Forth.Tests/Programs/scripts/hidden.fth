: STEP ( -- n )  7 ;
: JSON-TEXT ( -- n )  9 ;
STEP .  ' STEP  ALSO SQL  ' STEP = .  PREVIOUS
: CHANGES ( -- n )  3 ;
ALSO JSON PREVIOUS
: JSON-NUMBER ( -- n )  5 ;
VOCABULARY MINE  ALSO MINE DEFINITIONS
: JSON-ARRAY ( -- )  ;
PREVIOUS DEFINITIONS
ALSO JSON DEFINITIONS
: JSON-OBJECT ( -- )  ;
PREVIOUS DEFINITIONS
CREATE XML-TEXT  3 ,
: MAIN ( -- )  ;
ALSO PROJECT PREVIOUS
0 WARNINGS !  : JSON-STRING ( -- )  ;  -1 WARNINGS !
JSON-NUMBER .  ALSO JSON  JSON-NUMBER 5 = .
\ Output: 7 0 5 0
\ Error: hidden.fth:3:22: warning: step in sql hides step in forth. [hidden-word]
\ Error: hidden.fth:4:1: warning: CHANGES has the name of a word in the sql word list, so also sql hides it. [hidden-word]
\ Error: hidden.fth:5:6: warning: json-text in json hides json-text in forth. [hidden-word]
\ Error: hidden.fth:6:1: warning: JSON-NUMBER has the name of a word in the json word list, so also json hides it. [hidden-word]
\ Error: hidden.fth:8:1: warning: JSON-ARRAY has the name of a word in the json word list, so also json hides it. [hidden-word]
\ Error: hidden.fth:11:1: warning: JSON-OBJECT replaces a built-in word. [redefined]
