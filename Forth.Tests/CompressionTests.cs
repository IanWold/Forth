using System.Buffers.Binary;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Forth.Tests;

public class CompressionTests : IDisposable {
    private static readonly string Workspace = Suite.CreateWorkspace(nameof(CompressionTests));

    private static readonly CompressionLevel[] Levels = [CompressionLevel.NoCompression, CompressionLevel.Fastest, CompressionLevel.Optimal, CompressionLevel.SmallestSize];

    private readonly string previous = Environment.CurrentDirectory;
    private readonly StringWriter printed = new();
    private readonly Interpreter interpreter;

    public CompressionTests() {
        Environment.CurrentDirectory = Workspace;
        interpreter = new Interpreter(new Output(printed), new Input(TextReader.Null), errors: printed);
        Run(": SAVED ( addr1 u1 addr2 u2 -- ) W/O BIN CREATE-FILE THROW  DUP >R WRITE-FILE THROW  R> CLOSE-FILE THROW ;");
        Run(": SLURPED ( addr u -- addr2 u2 ) R/O BIN OPEN-FILE THROW  DUP SLURP-FID  ROT CLOSE-FILE THROW ;");
        Run(": .NAME ( addr u -- ) TYPE CR ;");
    }

    public static TheoryData<string> Samples =>
        ["empty", "byte", "run", "text", "random", "mixed", "source"];

    public void Dispose() {
        Environment.CurrentDirectory = previous;
        GC.SuppressFinalize(this);
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public void DotNetUnpacksWhatIansForthPacks(string name) {
        var data = Sample(name);

        Assert.Equal(data, Unpack(new DeflateStream(new MemoryStream(Deflate.Compress(data)), CompressionMode.Decompress)));
        Assert.Equal(data, Unpack(new GZipStream(new MemoryStream(Deflate.Gzip(data)), CompressionMode.Decompress)));
        Assert.Equal(data, Unpack(new ZLibStream(new MemoryStream(Deflate.Zlib(data)), CompressionMode.Decompress)));
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public void IansForthUnpacksWhatDotNetPacks(string name) {
        var data = Sample(name);

        foreach (var level in Levels) {
            Assert.Equal(data, Unpack(new InflateStream(new MemoryStream(Pack(data, stream => new DeflateStream(stream, level))), zlib: false)));
            Assert.Equal(data, Unpack(new GunzipStream(new MemoryStream(Pack(data, stream => new GZipStream(stream, level))))));

            var zlib = Pack(data, stream => new ZLibStream(stream, level));

            Assert.True(InflateStream.IsZlib(zlib));
            Assert.Equal(data, Unpack(new InflateStream(new MemoryStream(zlib), zlib: true)));
        }
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public void PacksAsSmallAsDotNetsOptimalLevel(string name) {
        var data = Sample(name);

        Assert.True(Deflate.Compress(data).Length <= Pack(data, stream => new DeflateStream(stream, CompressionLevel.Optimal)).Length + 8);
    }

    [Fact]
    public void GunzipReadsAFileFromDotNet() {
        var text = string.Join('\n', Enumerable.Range(0, 2000).Select(i => $"Line {i}: café ☕"));

        File.WriteAllBytes("dotnet.gz", Pack(Encoding.UTF8.GetBytes(text), stream => new GZipStream(stream, CompressionLevel.Optimal)));

        Assert.Equal(text, Run("S\" dotnet.gz\" SLURPED  2DUP GUNZIP  2DUP UTF8> TYPE  DROP FREE THROW  DROP FREE THROW"));
        Assert.Equal(text.Split('\n').Length.ToString(), Run("VARIABLE SEEN  : COUNTED ( addr u -- ) 2DROP 1 SEEN +! ;  S\" dotnet.gz\" R/O OPEN-FILE THROW OPEN-GUNZIP  DUP ' COUNTED EACH-LINE  CLOSE-FILE THROW  SEEN @ 0 .R"));
    }

    [Fact]
    public void DotNetReadsAFileFromGzip() {
        Run("S\" café ☕\" >UTF8 GZIP  2DUP S\" forth.gz\" SAVED  DROP FREE THROW");

        Assert.Equal("café ☕", Encoding.UTF8.GetString(Unpack(new GZipStream(File.OpenRead("forth.gz"), CompressionMode.Decompress))));
    }

    [Fact]
    public void UnzipReadsWhatZipArchiveWrites() {
        var random = Sample("random");

        using (var zip = ZipFile.Open("site.zip", ZipArchiveMode.Create)) {
            Add(zip, "index.html", "<h1>Hello</h1>"u8, CompressionLevel.Optimal);
            Add(zip, "stored.txt", "Kept as it is"u8, CompressionLevel.NoCompression);
            Add(zip, "empty.txt", [], CompressionLevel.Optimal);
            zip.CreateEntry("pages/");
            Add(zip, "pages/日本.txt", "こんにちは"u8, CompressionLevel.Fastest);
            Add(zip, "random.bin", random, CompressionLevel.SmallestSize);
        }

        Assert.Equal("index.html\nstored.txt\nempty.txt\npages/日本.txt\nrandom.bin\n", Run("S\" site.zip\" ' .NAME ZIP-FILES"));
        Assert.Equal("<h1>Hello</h1>", Run("S\" index.html\" S\" site.zip\" UNZIP-FILE  2DUP TYPE  DROP FREE THROW"));
        Assert.Equal("Kept as it is", Run("S\" stored.txt\" S\" site.zip\" UNZIP-FILE  2DUP TYPE  DROP FREE THROW"));
        Assert.Equal("0", Run("S\" empty.txt\" S\" site.zip\" UNZIP-FILE  DUP 0 .R  DROP FREE THROW"));
        Assert.Equal("こんにちは", Run("S\" pages/日本.txt\" S\" site.zip\" UNZIP-FILE  2DUP UTF8> TYPE  DROP FREE THROW"));

        Run("S\" random.bin\" S\" site.zip\" UNZIP-FILE  2DUP S\" random.out\" SAVED  DROP FREE THROW");

        Assert.Equal(random, File.ReadAllBytes("random.out"));
        Assert.Equal(Errors.MissingFile, Thrown("S\" pages/\" S\" site.zip\" UNZIP-FILE"));
        Assert.Equal(Errors.MissingFile, Thrown("S\" nothing.txt\" S\" site.zip\" UNZIP-FILE"));
        Assert.Equal(Errors.MissingFile, Thrown("S\" index.html\" S\" nothing.zip\" UNZIP-FILE"));
        Assert.Equal(Errors.MissingFile, Thrown("S\" nothing.zip\" ' .NAME ZIP-FILES"));
    }

    [Fact]
    public void UnzipReadsZip64() {
        using (var zip = ZipFile.Open("many.zip", ZipArchiveMode.Create)) {
            for (var i = 0; i < 70_000; i++) {
                Add(zip, $"{i}.txt", Encoding.UTF8.GetBytes($"{i}"), CompressionLevel.NoCompression);
            }
        }

        Assert.Equal("70000", Run("VARIABLE FILES  : COUNTED ( addr u -- ) 2DROP 1 FILES +! ;  S\" many.zip\" ' COUNTED ZIP-FILES  FILES @ 0 .R"));
        Assert.Equal("69999", Run("S\" 69999.txt\" S\" many.zip\" UNZIP-FILE  2DUP TYPE  DROP FREE THROW"));
    }

    [Fact]
    public void UnzipStopsAtAllocatesLimit() {
        using (var zip = ZipFile.Open("bomb.zip", ZipArchiveMode.Create)) {
            Add(zip, "zeros.bin", new byte[Memory.Limit + 1], CompressionLevel.Optimal);
            Add(zip, "small.bin", new byte[1000], CompressionLevel.Optimal);
        }

        Assert.True(new FileInfo("bomb.zip").Length < 100_000);
        Assert.Equal(-59, Thrown("S\" zeros.bin\" S\" bomb.zip\" UNZIP-FILE"));

        var bytes = File.ReadAllBytes("bomb.zip");
        var central = Central(bytes, "small.bin");

        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(central + 24), 10);
        File.WriteAllBytes("lying.zip", bytes);

        Assert.Equal(Errors.InvalidArchive, Thrown("S\" small.bin\" S\" lying.zip\" UNZIP-FILE"));
    }

    [Fact]
    public void UnzipRefusesWhatItCantRead() {
        using (var zip = ZipFile.Open("odd.zip", ZipArchiveMode.Create)) {
            Add(zip, "secret.txt", "Hidden"u8, CompressionLevel.Optimal);
            Add(zip, "lzma.txt", "Squeezed"u8, CompressionLevel.Optimal);
            Add(zip, "damaged.txt", "Damaged"u8, CompressionLevel.Optimal);
        }

        var bytes = File.ReadAllBytes("odd.zip");

        bytes[Central(bytes, "secret.txt") + 8] |= 1;
        bytes[Central(bytes, "lzma.txt") + 10] = 14;
        bytes[Central(bytes, "damaged.txt") + 16] ^= 0xFF;
        File.WriteAllBytes("odd.zip", bytes);
        File.WriteAllBytes("short.zip", bytes[..^10]);
        File.WriteAllText("text.zip", "Not a zip file at all");

        Assert.Equal(Errors.Unsupported, Thrown("S\" secret.txt\" S\" odd.zip\" UNZIP-FILE"));
        Assert.Equal(Errors.Unsupported, Thrown("S\" lzma.txt\" S\" odd.zip\" UNZIP-FILE"));
        Assert.Equal(Errors.InvalidArchive, Thrown("S\" damaged.txt\" S\" odd.zip\" UNZIP-FILE"));
        Assert.Equal(Errors.InvalidArchive, Thrown("S\" short.zip\" ' .NAME ZIP-FILES"));
        Assert.Equal(Errors.InvalidArchive, Thrown("S\" text.zip\" ' .NAME ZIP-FILES"));
        Assert.Equal(Errors.InvalidArchive, Thrown("S\" secret.txt\" S\" text.zip\" UNZIP-FILE"));
    }

    [Theory]
    [InlineData(TarEntryFormat.V7, false)]
    [InlineData(TarEntryFormat.Ustar, false)]
    [InlineData(TarEntryFormat.Pax, false)]
    [InlineData(TarEntryFormat.Gnu, false)]
    [InlineData(TarEntryFormat.Pax, true)]
    [InlineData(TarEntryFormat.Gnu, true)]
    public void UntarReadsWhatTarWriterWrites(TarEntryFormat format, bool gzip) {
        var random = Sample("random");
        var deep = string.Join('/', Enumerable.Repeat("folder", 20)) + "/deep.txt";
        var longName = new string('n', 200) + ".txt";
        var regular = format == TarEntryFormat.V7 ? TarEntryType.V7RegularFile : TarEntryType.RegularFile;
        var names = new List<string> { "a.txt", "random.bin" };
        var path = $"site-{format}{(gzip ? ".tgz" : ".tar")}";

        using (var file = File.Create(path))
        using (var output = gzip ? new GZipStream(file, CompressionLevel.Optimal) : (Stream)file)
        using (var tar = new TarWriter(output, format)) {
            tar.WriteEntry(Entry(format, TarEntryType.Directory, "folder/"));
            tar.WriteEntry(Entry(format, regular, "a.txt", "Hello"u8.ToArray()));
            tar.WriteEntry(Entry(format, TarEntryType.SymbolicLink, "link.txt"));
            tar.WriteEntry(Entry(format, regular, "random.bin", random));

            if (format != TarEntryFormat.V7) {
                tar.WriteEntry(Entry(format, regular, deep, "Deep"u8.ToArray()));
                names.Add(deep);
            }

            if (format is TarEntryFormat.Pax or TarEntryFormat.Gnu) {
                tar.WriteEntry(Entry(format, regular, longName, "Long"u8.ToArray()));
                tar.WriteEntry(Entry(format, regular, "日本.txt", "こんにちは"u8.ToArray()));
                names.Add(longName);
                names.Add("日本.txt");
            }
        }

        Assert.Equal(string.Concat(names.Select(name => name + "\n")), Run($"S\" {path}\" ' .NAME TAR-FILES"));
        Assert.Equal("Hello", Run($"S\" a.txt\" S\" {path}\" UNTAR-FILE  2DUP TYPE  DROP FREE THROW"));

        Run($"S\" random.bin\" S\" {path}\" UNTAR-FILE  2DUP S\" random.out\" SAVED  DROP FREE THROW");

        Assert.Equal(random, File.ReadAllBytes("random.out"));
        Assert.Equal(Errors.MissingFile, Thrown($"S\" link.txt\" S\" {path}\" UNTAR-FILE"));
        Assert.Equal(Errors.MissingFile, Thrown($"S\" folder/\" S\" {path}\" UNTAR-FILE"));

        if (format != TarEntryFormat.V7) {
            Assert.Equal("Deep", Run($"S\" {deep}\" S\" {path}\" UNTAR-FILE  2DUP TYPE  DROP FREE THROW"));
        }

        if (format is TarEntryFormat.Pax or TarEntryFormat.Gnu) {
            Assert.Equal("Long", Run($"S\" {longName}\" S\" {path}\" UNTAR-FILE  2DUP TYPE  DROP FREE THROW"));
            Assert.Equal("こんにちは", Run($"S\" 日本.txt\" S\" {path}\" UNTAR-FILE  2DUP UTF8> TYPE  DROP FREE THROW"));
        }
    }

    [Fact]
    public void UntarFindsDamage() {
        using (var tar = new TarWriter(File.Create("good.tar"), TarEntryFormat.Ustar)) {
            tar.WriteEntry(Entry(TarEntryFormat.Ustar, TarEntryType.RegularFile, "a.txt", "Hello"u8.ToArray()));
            tar.WriteEntry(Entry(TarEntryFormat.Ustar, TarEntryType.RegularFile, "b.txt", new byte[2000]));
        }

        var bytes = File.ReadAllBytes("good.tar");

        File.WriteAllBytes("short.tar", bytes[..1500]);
        bytes[10] ^= 1;
        File.WriteAllBytes("checksum.tar", bytes);
        File.WriteAllBytes("short.tgz", Pack(File.ReadAllBytes("good.tar"), stream => new GZipStream(stream, CompressionLevel.Optimal))[..100]);

        Assert.Equal("a.txt\nb.txt\n", Run("S\" good.tar\" ' .NAME TAR-FILES"));
        Assert.Equal(Errors.InvalidArchive, Thrown("S\" b.txt\" S\" short.tar\" UNTAR-FILE"));
        Assert.Equal(Errors.InvalidArchive, Thrown("S\" checksum.tar\" ' .NAME TAR-FILES"));
        Assert.Equal(Errors.InvalidArchive, Thrown("S\" short.tgz\" ' .NAME TAR-FILES"));
    }

    [Fact(Timeout = 30_000)]
    public async Task OpenGunzipReadsASocket() {
        var listener = new TcpListener(IPAddress.Loopback, 0);

        listener.Start();

        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var lines = string.Concat(Enumerable.Range(1, 1000).Select(i => $"{i}\n"));
        var sending = Task.Run(async () => {
            using var client = await listener.AcceptTcpClientAsync();
            using var stream = client.GetStream();

            await stream.WriteAsync(Pack(Encoding.UTF8.GetBytes(lines), output => new GZipStream(output, CompressionLevel.Optimal)));
        });

        Assert.Equal("500500", Run($"ALSO NET  VARIABLE TOTAL  : ADDED ( addr u -- ) S>N? DROP TOTAL +! ;  S\" 127.0.0.1\" {port} OPEN-SOCKET OPEN-GUNZIP  DUP ' ADDED EACH-LINE  CLOSE-FILE THROW  TOTAL @ 0 .R  PREVIOUS"));

        await sending;
        listener.Stop();
    }

    private string Run(string code) {
        printed.GetStringBuilder().Clear();

        if (interpreter.Interpret(code) is Error error) {
            Assert.Fail($"{code}: {error.Message}");
        }

        return printed.ToString();
    }

    private long Thrown(string code) =>
        Assert.IsType<Error>(interpreter.Interpret(code).Value).Code;

    private static byte[] Sample(string name) =>
        name switch {
            "empty" => [],
            "byte" => [42],
            "run" => Enumerable.Repeat((byte)'a', 300_000).ToArray(),
            "text" => Encoding.UTF8.GetBytes(string.Join(' ', Enumerable.Range(0, 20_000).Select(i => $"word {i} of {i % 7} in the text"))),
            "random" => Random(100_000),
            "mixed" => [.. Sample("text"), .. Random(50_000), .. Sample("run"), .. Sample("text")],
            _ => File.ReadAllBytes(Path.Combine(Suite.Root, "Forth", "Deflate.cs")),
        };

    private static byte[] Random(int length) {
        var bytes = new byte[length];

        new Random(28).NextBytes(bytes);

        return bytes;
    }

    private static byte[] Pack(byte[] data, Func<Stream, Stream> compressor) {
        var packed = new MemoryStream();

        using (var stream = compressor(packed)) {
            stream.Write(data);
        }

        return packed.ToArray();
    }

    private static byte[] Unpack(Stream stream) {
        using var unpacked = new MemoryStream();

        using (stream) {
            stream.CopyTo(unpacked);
        }

        return unpacked.ToArray();
    }

    private static void Add(ZipArchive zip, string name, ReadOnlySpan<byte> data, CompressionLevel level) {
        using var stream = zip.CreateEntry(name, level).Open();

        stream.Write(data);
    }

    private static int Central(byte[] zip, string name) {
        var encoded = Encoding.UTF8.GetBytes(name);

        for (var at = zip.Length - 46; at >= 0; at--) {
            if (BinaryPrimitives.ReadUInt32LittleEndian(zip.AsSpan(at)) == 0x02014B50 && zip.AsSpan(at + 46).StartsWith(encoded) && BinaryPrimitives.ReadUInt16LittleEndian(zip.AsSpan(at + 28)) == encoded.Length) {
                return at;
            }
        }

        throw new InvalidOperationException($"{name} isn't in the zip file.");
    }

    private static TarEntry Entry(TarEntryFormat format, TarEntryType type, string name, byte[]? data = null) {
        TarEntry entry = format switch {
            TarEntryFormat.V7 => new V7TarEntry(type, name),
            TarEntryFormat.Ustar => new UstarTarEntry(type, name),
            TarEntryFormat.Pax => new PaxTarEntry(type, name),
            _ => new GnuTarEntry(type, name),
        };

        if (type == TarEntryType.SymbolicLink) {
            entry.LinkName = "a.txt";
        }

        if (data is not null) {
            entry.DataStream = new MemoryStream(data);
        }

        return entry;
    }
}
