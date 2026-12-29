\ Environment: IANS_FORTH_TEST_ADDRESSES=16,1000000
INCLUDE ../tester.fth

TESTING THE REASON WHEN EVERY BLOCK OF MEMORY IS IN USE

1000 ALLOCATE THROW CONSTANT HELD
VARIABLE #HELD
: FILL-MEMORY ( -- )
    BEGIN  1 ALLOCATE  DUP 0=  WHILE  DROP  HELD #HELD @ CELLS + !  1 #HELD +!  REPEAT
    NIP THROW ;
: GIVE-BACK ( -- )  #HELD @ 0 ?DO  HELD I CELLS + @ FREE THROW  LOOP  0 #HELD ! ;
: WHEN-FULL ( xt -- n )  ['] FILL-MEMORY CATCH DROP  CATCH  GIVE-BACK ;
: NUMBER-TEXT ( -- )  42 N>S 2DROP ;
: NEW-VECTOR ( -- )  VECTOR DROP ;

T{ ' FILL-MEMORY CATCH  GIVE-BACK -> -59 }T
T{ -59 ERROR$ S" Requires a free block of memory, but every block is in use." STR= -> TRUE }T
T{ ' NUMBER-TEXT WHEN-FULL -> -59 }T
T{ -59 ERROR$ S" Requires a free block of memory, but every block is in use." STR= -> TRUE }T
T{ ' NEW-VECTOR WHEN-FULL -> -59 }T
T{ -59 ERROR$ S" Requires a free block of memory, but every block is in use." STR= -> TRUE }T
T{ HELD FREE -> 0 }T
