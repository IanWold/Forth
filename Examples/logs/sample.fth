REQUIRE traffic.fth

S" sample" DIR-EXISTS? 0= [IF]  S" sample" MAKE-DIR THROW  [THEN]
S" sample/access.log" WRITE-SAMPLE
