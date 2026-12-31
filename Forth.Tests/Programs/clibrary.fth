C-LIBRARY ctest-script
S" ctest" ADD-LIB
C-FUNCTION CT-CALL-ON-THREAD call_on_thread func -- void
C-FUNCTION CT-CALL-VOID call_void func -- void
C-FUNCTION CT-KEEP keep_callback func -- void
C-FUNCTION CT-KEPT kept_callback -- a
C-FUNCTION CT-RUN-STEPS run_steps int int func -- int
BLOCKING
C-FUNCTION CT-SLEEP sleep_ms int -- void
BLOCKING
C-FUNCTION CT-NAP announce_sleep_ms int -- void
BLOCKING
C-FUNCTION CT-STEPS-DONE steps_done -- int
END-C-LIBRARY
C-CALLBACK CT-PROGRESS -- int
1 ON-THROW
C-CALLBACK CT-VOID-CALLBACK -- void
