\ The first use of each of these words, in a program that hasn't used any others.
HERE 1 ' FMEAN CATCH . 2DROP
HERE UNUSED
PAD 1 FMEAN FDROP
UNUSED - SWAP HERE - . .
CREATE SAMPLE 0 ,
SAMPLE 1 95E FPERCENTILE FDROP
42 ,
HERE SAMPLE - . SAMPLE CELL+ @ . CR
\ Output: -9 0 0 2 42
