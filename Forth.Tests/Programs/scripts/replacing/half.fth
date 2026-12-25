: HALF ( fileid -- )  S" New sett" 2 PICK WRITE-FILE THROW  FLUSH-FILE THROW  ." halfway" CR  60000 MS ;
S" settings.txt" W/O ' HALF REPLACE-FILE-EXECUTE
