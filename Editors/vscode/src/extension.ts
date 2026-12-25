import { execFile } from "node:child_process";
import { homedir } from "node:os";
import { basename, dirname, join, relative } from "node:path";
import * as vscode from "vscode";
import { DidChangeConfigurationNotification, LanguageClient } from "vscode-languageclient/node";

const minimum = [0, 12, 0];
const installPage = "https://ian.wold.guru/Forth/install.html";

let client: LanguageClient | undefined;
let prompt: vscode.Terminal | undefined;

export async function activate(context: vscode.ExtensionContext): Promise<void> {
    context.subscriptions.push(
        vscode.commands.registerCommand("iansForth.runFile", (uri?: vscode.Uri) => runFile(uri, "Run", [])),
        vscode.commands.registerCommand("iansForth.testFile", (uri?: vscode.Uri) => runFile(uri, "Test", ["--test"])),
        vscode.commands.registerCommand("iansForth.buildProject", buildProject),
        vscode.commands.registerCommand("iansForth.sendSelection", sendSelection),
        vscode.commands.registerCommand("iansForth.restartServer", restart),
        vscode.workspace.onDidChangeConfiguration(event => {
            if (event.affectsConfiguration("iansForth.path")) {
                void restart();
            }
            else if (event.affectsConfiguration("iansForth.markNonStandardWords") && client?.isRunning() === true) {
                void client.sendNotification(DidChangeConfigurationNotification.type, { settings: settings() });
            }
        }),
        vscode.window.onDidCloseTerminal(terminal => {
            if (terminal === prompt) {
                prompt = undefined;
            }
        }),
    );

    await start();
}

export async function deactivate(): Promise<void> {
    await stop();
}

function settings(): { iansForth: { markNonStandardWords: boolean } } {
    return { iansForth: { markNonStandardWords: vscode.workspace.getConfiguration("iansForth").get<boolean>("markNonStandardWords", false) } };
}

function executable(): string {
    const configured = vscode.workspace.getConfiguration("iansForth").get<string>("path", "").trim();

    if (configured === "") {
        return "ians-forth";
    }

    return configured === "~" || configured.startsWith("~/") ? join(homedir(), configured.slice(1)) : configured;
}

async function start(): Promise<void> {
    const command = executable();
    const problem = await check(command);

    if (problem !== undefined) {
        void vscode.window.showErrorMessage(problem, "Install", "Open Settings").then(choice => {
            if (choice === "Install") {
                void vscode.env.openExternal(vscode.Uri.parse(installPage));
            }
            else if (choice === "Open Settings") {
                void vscode.commands.executeCommand("workbench.action.openSettings", "iansForth.path");
            }
        });

        return;
    }

    client = new LanguageClient(
        "iansForth",
        "Ian's Forth",
        { command, args: ["--lsp"], options: { cwd: vscode.workspace.workspaceFolders?.[0]?.uri.fsPath ?? homedir() } },
        { documentSelector: [{ scheme: "file", language: "forth" }, { scheme: "untitled", language: "forth" }], initializationOptions: settings },
    );

    try {
        await client.start();
    }
    catch (error) {
        void vscode.window.showErrorMessage(`Ian's Forth's language server didn't start: ${error instanceof Error ? error.message : String(error)}`);
    }
}

async function stop(): Promise<void> {
    const running = client;

    client = undefined;

    try {
        await running?.dispose();
    }
    catch {
    }
}

async function restart(): Promise<void> {
    await stop();
    await start();
}

function check(command: string): Promise<string | undefined> {
    const needed = minimum.join(".");

    return new Promise(resolve => {
        execFile(command, ["--version"], { timeout: 10_000, windowsHide: true }, (error, stdout) => {
            if (error !== null && (error as NodeJS.ErrnoException).code === "ENOENT") {
                resolve(command === "ians-forth"
                    ? "ians-forth isn't on your PATH, so the language server can't start. Install Ian's Forth, or set iansForth.path to where ians-forth is."
                    : `There's no ${command}, so the language server can't start. Install Ian's Forth, or set iansForth.path to where ians-forth is.`);
                return;
            }

            const version = /^Ian's Forth (\d+)\.(\d+)\.(\d+)/m.exec(stdout);

            if (version !== null) {
                const found = version.slice(1, 4).map(Number);
                const older = found.findIndex((part, i) => part !== minimum[i]);

                resolve(older >= 0 && found[older] < minimum[older]
                    ? `${command} is Ian's Forth ${found.join(".")}, and the language server needs ${needed} or later. Install the latest release to update it.`
                    : undefined);
                return;
            }

            resolve(stdout.startsWith("Ian's Forth")
                ? undefined
                : `${command} didn't say which Ian's Forth it is, so it's older than ${needed}, which the language server needs, or it isn't Ian's Forth. Install the latest release to update it.`);
        });
    });
}

async function runFile(uri: vscode.Uri | undefined, verb: string, flags: string[]): Promise<void> {
    const document = uri !== undefined
        ? await vscode.workspace.openTextDocument(uri)
        : vscode.window.activeTextEditor?.document;

    if (document === undefined || document.languageId !== "forth") {
        void vscode.window.showWarningMessage("Open a Forth file first.");
        return;
    }

    if (document.isUntitled) {
        void vscode.window.showWarningMessage("Save the file first, so that ians-forth can read it.");
        return;
    }

    const folder = vscode.workspace.getWorkspaceFolder(document.uri);
    const cwd = folder?.uri.fsPath ?? dirname(document.uri.fsPath);

    await execute(`${verb} ${basename(document.uri.fsPath)}`, [...flags, relative(cwd, document.uri.fsPath)], cwd, folder, flags.length === 0);
}

async function buildProject(): Promise<void> {
    const document = vscode.window.activeTextEditor?.document;
    const file = document !== undefined && document.uri.scheme === "file" ? document.uri : undefined;
    const folder = file !== undefined ? vscode.workspace.getWorkspaceFolder(file) : vscode.workspace.workspaceFolders?.[0];
    const cwd = file !== undefined ? dirname(file.fsPath) : folder?.uri.fsPath;

    if (cwd === undefined) {
        void vscode.window.showWarningMessage("Open a folder with a project.fth, or a file in one, first.");
        return;
    }

    await execute("Build", ["--build"], cwd, folder, false);
}

async function execute(name: string, args: string[], cwd: string, folder: vscode.WorkspaceFolder | undefined, focus: boolean): Promise<void> {
    if (vscode.workspace.workspaceFolders === undefined) {
        const choice = await vscode.window.showWarningMessage("VS Code runs tasks only in a folder, so open the file's folder to run it.", "Open Folder");

        if (choice === "Open Folder") {
            await vscode.commands.executeCommand("vscode.openFolder", vscode.Uri.file(cwd));
        }

        return;
    }

    const task = new vscode.Task(
        { type: "ians-forth" },
        folder ?? vscode.TaskScope.Workspace,
        name,
        "Ian's Forth",
        new vscode.ProcessExecution(executable(), args, { cwd }),
        [],
    );

    task.presentationOptions = { reveal: vscode.TaskRevealKind.Always, focus, clear: true, showReuseMessage: false };

    await vscode.tasks.executeTask(task);
}

async function sendSelection(): Promise<void> {
    const editor = vscode.window.activeTextEditor;

    if (editor === undefined) {
        return;
    }

    const text = editor.selections
        .map(selection => selection.isEmpty ? editor.document.lineAt(selection.active.line).text : editor.document.getText(selection))
        .join("\n");

    if (prompt === undefined || prompt.exitStatus !== undefined) {
        const folder = vscode.workspace.getWorkspaceFolder(editor.document.uri) ?? vscode.workspace.workspaceFolders?.[0];
        const cwd = folder?.uri.fsPath ?? (editor.document.uri.scheme === "file" ? dirname(editor.document.uri.fsPath) : undefined);

        prompt = vscode.window.createTerminal({ name: "Ian's Forth", shellPath: executable(), ...(cwd !== undefined ? { cwd } : {}) });

        await prompt.processId;
        await new Promise(resolve => setTimeout(resolve, 500));
    }

    prompt.show(true);
    prompt.sendText(text);
}
