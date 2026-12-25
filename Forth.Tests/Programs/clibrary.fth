C-LIBRARY ctest-script
S" ctest" ADD-LIB
C-FUNCTION CT-CALL-ON-THREAD call_on_thread func -- void
C-FUNCTION CT-CALL-VOID call_void func -- void
C-FUNCTION CT-KEEP keep_callback func -- void
C-FUNCTION CT-KEPT kept_callback -- a
C-FUNCTION CT-SLEEP sleep_ms int -- void
BLOCKING
END-C-LIBRARY
C-CALLBACK CT-VOID-CALLBACK -- void
