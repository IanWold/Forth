import { spawnSync } from "node:child_process";
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";

const executable = process.env["VSCODE_EXECUTABLE"];

if (executable === undefined || executable === "") {
    console.error("Set VSCODE_EXECUTABLE to the VS Code program to test in, such as /usr/share/code/code.");
    process.exit(1);
}

const root = resolve(__dirname, "..", "..");
const extension = process.env["EXTENSION_PATH"] || root;
const profile = mkdtempSync(join(tmpdir(), "ians-forth-vscode-"));
const forth = process.env["IANS_FORTH"];
const env = Object.fromEntries(Object.entries(process.env).filter(([name]) => !name.startsWith("VSCODE_") && !name.startsWith("ELECTRON_")));

try {
    if (forth !== undefined && forth !== "") {
        mkdirSync(join(profile, "user", "User"), { recursive: true });
        writeFileSync(join(profile, "user", "User", "settings.json"), JSON.stringify({ "iansForth.path": resolve(forth) }));
    }

    const result = spawnSync(executable, [
        join(root, "test", "workspace"),
        `--extensionDevelopmentPath=${extension}`,
        `--extensionTestsPath=${join(__dirname, "suite")}`,
        `--user-data-dir=${join(profile, "user")}`,
        `--extensions-dir=${join(profile, "extensions")}`,
        "--disable-extensions",
        "--disable-workspace-trust",
        "--skip-welcome",
        "--skip-release-notes",
        "--disable-gpu",
        "--no-sandbox",
        ...process.argv.slice(2),
    ], { stdio: "inherit", env });

    process.exitCode = result.status ?? 1;
}
finally {
    rmSync(profile, { recursive: true, force: true });
}
