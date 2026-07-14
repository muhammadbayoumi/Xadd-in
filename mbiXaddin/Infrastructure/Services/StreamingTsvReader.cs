/* ========================================================================================================
 * FILE: StreamingTsvReader.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * Lazily reads a TSV payload line-by-line from a TextReader (defect #7's end-to-end streaming). The header
 * is consumed once in the constructor; ReadDataRows then yields one string[] per data row on demand, so the
 * full row set is NEVER materialized in memory — peak stays at a single row regardless of source size (the
 * antidote to OutOfMemory on 32-bit Office). Replaces the old DataIngestionService.ParseTsv, which split the
 * whole payload into a List<string[]> up front.
 *
 * Line/skip semantics are kept identical to the old ParseTsv: the first line is the header, `skipRows`
 * lines after it are dropped, and whitespace-only lines are skipped (never yielded). BOM handling is the
 * ONE deliberate change: FromStream builds a StreamReader with byte-order-mark detection, so a UTF-8 BOM is
 * stripped from the first header cell (the old Encoding.UTF8.GetString path left it, silently breaking the
 * first column's header match — defect #7 test decision).
 *
 * Pure and dependency-free (System.IO only) so the parsing contract is exhaustively unit-testable in
 * isolation with a StringReader/MemoryStream, mirroring BatchAccumulator / DecisionFingerprint.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace mbiXaddin.Infrastructure.Services
{
    /// <summary>
    /// Streams a TSV payload one row at a time. The constructor reads the header line eagerly (exposed as
    /// <see cref="Headers"/>); <see cref="ReadDataRows"/> lazily yields the remaining rows. The underlying
    /// reader is forward-only, so ReadDataRows enumerates the source ONCE. Dispose closes the reader.
    /// </summary>
    public sealed class StreamingTsvReader : IDisposable
    {
        // 64 KB read buffer: fewer syscalls when re-reading a large staged file from local disk than the
        // 1 KB StreamReader default, at negligible memory cost (defect #7 perf note).
        private const int ReadBufferBytes = 64 * 1024;

        private readonly TextReader _reader;
        private bool _disposed;

        /// <summary>The header cells (first line split on tab). Empty when the source had no lines at all.</summary>
        public string[] Headers { get; }

        /// <summary>
        /// Wraps a TextReader and consumes its first line as the header. Takes ownership of the reader
        /// (disposed by <see cref="Dispose"/>). Used directly by tests with a StringReader.
        /// </summary>
        public StreamingTsvReader(TextReader reader)
        {
            _reader = reader ?? throw new ArgumentNullException(nameof(reader));

            string headerLine = _reader.ReadLine();
            Headers = headerLine == null ? Array.Empty<string>() : headerLine.Split('\t');
        }

        /// <summary>
        /// Builds a UTF-8 reader over <paramref name="stream"/> with BOM detection (so a leading BOM is
        /// stripped) and consumes the header line. This is the production entry point used against a staged
        /// source file. When <paramref name="leaveOpen"/> is false (default), disposing this reader also
        /// disposes the stream.
        /// </summary>
        public static StreamingTsvReader FromStream(Stream stream, bool leaveOpen = false)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));

            var sr = new StreamReader(
                stream,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                detectEncodingFromByteOrderMarks: true,
                bufferSize: ReadBufferBytes,
                leaveOpen: leaveOpen);

            return new StreamingTsvReader(sr);
        }

        /// <summary>
        /// Lazily yields each data row as its tab-split cells. Skips <paramref name="skipRows"/> lines right
        /// after the header, then skips any whitespace-only line (never yielded), matching the old ParseTsv.
        /// Forward-only: enumerate at most once.
        /// </summary>
        public IEnumerable<string[]> ReadDataRows(int skipRows)
        {
            for (int i = 0; i < skipRows; i++)
            {
                if (_reader.ReadLine() == null)
                    yield break; // fewer lines than skipRows — nothing left to yield
            }

            string line;
            while ((line = _reader.ReadLine()) != null)
            {
                if (!string.IsNullOrWhiteSpace(line))
                    yield return line.Split('\t');
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _reader.Dispose();
        }
    }
}
