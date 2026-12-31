#include <stdio.h>
#include <string.h>
#include <windows.h>

static BOOL WINAPI ignore(DWORD event) {
    (void)event;
    return TRUE;
}

static int fail(const char *what, PROCESS_INFORMATION *process) {
    fprintf(stderr, "%s: error %lu\n", what, GetLastError());

    if (process) {
        TerminateProcess(process->hProcess, 1);
    }

    return 2;
}

int main(int argc, char **argv) {
    if (argc < 3 || (strcmp(argv[1], "c") != 0 && strcmp(argv[1], "break") != 0 && strcmp(argv[1], "close") != 0)) {
        fputs("Usage: console-events c|break|close program [argument...]\n", stderr);
        return 2;
    }

    char command[32768] = "";
    size_t used = 0;

    for (int i = 2; i < argc; i++) {
        int wrote = snprintf(command + used, sizeof command - used, "%s\"%s\"", i > 2 ? " " : "", argv[i]);

        if (wrote < 0 || (size_t)wrote >= sizeof command - used) {
            fputs("The command is too long.\n", stderr);
            return 2;
        }

        used += (size_t)wrote;
    }

    SECURITY_ATTRIBUTES inherited = { sizeof inherited, NULL, TRUE };
    HANDLE reading;
    HANDLE writing;

    if (!CreatePipe(&reading, &writing, &inherited, 0) || !SetHandleInformation(reading, HANDLE_FLAG_INHERIT, 0)) {
        return fail("Unable to make a pipe", NULL);
    }

    HANDLE nothing = CreateFileA("NUL", GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, &inherited, OPEN_EXISTING, 0, NULL);
    STARTUPINFOA startup = { sizeof startup };
    PROCESS_INFORMATION process;

    startup.dwFlags = STARTF_USESTDHANDLES | STARTF_USESHOWWINDOW;
    startup.wShowWindow = SW_HIDE;
    startup.hStdInput = nothing;
    startup.hStdOutput = writing;
    startup.hStdError = writing;

    SetConsoleCtrlHandler(NULL, FALSE);

    if (!CreateProcessA(NULL, command, NULL, NULL, TRUE, CREATE_NEW_CONSOLE, NULL, NULL, &startup, &process)) {
        return fail("Unable to start the program", NULL);
    }

    CloseHandle(writing);
    CloseHandle(nothing);

    char heard[8192] = "";
    size_t kept = 0;
    DWORD got;

    while (strstr(heard, "Waiting") == NULL) {
        if (kept > sizeof heard / 2) {
            memmove(heard, heard + kept - 16, 16);
            kept = 16;
        }

        if (!ReadFile(reading, heard + kept, (DWORD)(sizeof heard - kept - 1), &got, NULL) || got == 0) {
            fputs("The program ended before it printed Waiting.\n", stderr);
            return 2;
        }

        fwrite(heard + kept, 1, got, stdout);
        kept += got;
        heard[kept] = 0;
    }

    fflush(stdout);
    FreeConsole();

    if (!AttachConsole(process.dwProcessId)) {
        return fail("Unable to attach to the program's console", &process);
    }

    if (strcmp(argv[1], "close") == 0) {
        HWND window = GetConsoleWindow();

        FreeConsole();

        if (window == NULL || !PostMessageA(window, WM_CLOSE, 0, 0)) {
            return fail("Unable to close the program's console window", &process);
        }
    }
    else {
        SetConsoleCtrlHandler(ignore, TRUE);

        if (!GenerateConsoleCtrlEvent(strcmp(argv[1], "c") == 0 ? CTRL_C_EVENT : CTRL_BREAK_EVENT, 0)) {
            return fail("Unable to send the event", &process);
        }

        Sleep(500);
        FreeConsole();
    }

    if (WaitForSingleObject(process.hProcess, 20000) != WAIT_OBJECT_0) {
        fputs("The program didn't end within 20 seconds.\n", stderr);
        TerminateProcess(process.hProcess, 1);
        return 2;
    }

    while (ReadFile(reading, heard, sizeof heard, &got, NULL) && got > 0) {
        fwrite(heard, 1, got, stdout);
    }

    DWORD status;

    GetExitCodeProcess(process.hProcess, &status);
    fflush(stdout);

    return (int)status;
}
