using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Forth;

internal class Blocks(Memory memory, string? path) {
    public const int Size = 1024;
    public const int LineLength = 64;
    private const int Count = 8;
    private const int Bytes = Size * sizeof(long);

    private readonly long[] numbers = new long[Count];
    private readonly bool[] updated = new bool[Count];
    private readonly long[] used = new long[Count];
    private long buffers;
    private long clock;
    private int current = -1;
    private SafeFileHandle? file;

    public bool ReadOnly { get; set; }

    public static bool IsValid(long number) =>
        number is >= 1 and <= int.MaxValue;

    public static Error Invalid(long number) =>
        new(Errors.InvalidBlock, $"Requires a block number from 1 to {int.MaxValue}, not {number}.");

    public bool TryFind(long number, out long address) {
        var index = Array.IndexOf(numbers, number);
        address = index < 0 ? 0 : Address(index);
        return index >= 0;
    }

    public Result Get(long number, bool read, out long address) {
        address = 0;

        if (!IsValid(number)) {
            return Invalid(number);
        }

        var index = Array.IndexOf(numbers, number);
        if (index < 0) {
            index = Victim();

            if (updated[index] && Write(index) is Error written) {
                return written;
            }

            numbers[index] = 0;

            if (read) {
                var cells = memory.Span(Address(index), Size);
                var bytes = MemoryMarshal.AsBytes(cells);
                var total = 0;

                try {
                    if (Open(create: false) is { } handle) {
                        var offset = (number - 1) * Bytes;
                        for (int count; total < bytes.Length && (count = RandomAccess.Read(handle, bytes[total..], offset + total)) > 0;) {
                            total += count;
                        }
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
                    return new Error(Errors.BlockRead, $"Unable to read block {number}: {exception.Message}");
                }

                cells[(total / sizeof(long))..].Fill(' ');
            }

            numbers[index] = number;
        }

        used[index] = ++clock;
        current = index;
        address = Address(index);

        return Result.Ok;
    }

    public Result Update() {
        if (current < 0 || numbers[current] == 0) {
            return new Error(Errors.InvalidBlock, "Requires a current block buffer.");
        }

        updated[current] = true;
        return Result.Ok;
    }

    public Result Save() {
        for (var i = 0; i < Count; i++) {
            if (updated[i] && Write(i) is Error error) {
                return error;
            }
        }

        return Result.Ok;
    }

    public Result Flush() {
        var result = Save();
        if (result is Ok) {
            Empty();
        }

        return result;
    }

    public void Empty() {
        Array.Clear(numbers);
        Array.Clear(updated);
        
        current = -1;
    }

    private int Victim() {
        var victim = 0;
        for (var i = 0; i < Count; i++) {
            if (numbers[i] == 0) {
                return i;
            }

            if (used[i] < used[victim]) {
                victim = i;
            }
        }

        return victim;
    }

    private long Address(int index) {
        if (buffers == 0) {
            buffers = memory.Allocate(Count * Size);
        }

        return buffers + index * Size;
    }

    private Result Write(int index) {
        var number = numbers[index];

        if (ReadOnly) {
            return Errors.Inspecting();
        }

        try {
            RandomAccess.Write(Open(create: true)!, MemoryMarshal.AsBytes(memory.Span(Address(index), Size)), (number - 1) * Bytes);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
            return new Error(Errors.BlockWrite, $"Unable to write block {number}: {exception.Message}");
        }

        updated[index] = false;
        return Result.Ok;
    }

    private SafeFileHandle? Open(bool create) {
        if (file is null && (create || File.Exists(path))) {
            file = File.OpenHandle(path ?? throw new DirectoryNotFoundException("Ian's Forth started in a folder that had been deleted."), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite);
        }

        return file;
    }
}
