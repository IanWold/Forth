using System.Diagnostics;

namespace Forth;

public class PipeChannel : StreamChannel {
    private readonly Process process;
    private readonly Output output;
    private readonly Thread? collector;
    private string printed = "";

    public PipeChannel(Process process, bool writing, bool binary, Output output)
        : base(writing ? process.StandardInput.BaseStream : process.StandardOutput.BaseStream, binary) {
        this.process = process;
        this.output = output;

        if (writing && process.StartInfo.RedirectStandardOutput) {
            collector = new Thread(() => printed = process.StandardOutput.ReadToEnd()) { IsBackground = true };
            collector.Start();
        }
    }

    public int Status { get; private set; }

    public override void Close() {
        try {
            base.Close();
        }
        finally {
            process.WaitForExit();
            collector?.Join();
            Status = process.ExitCode;
            output.Write(printed);
            process.Dispose();
        }
    }
}
