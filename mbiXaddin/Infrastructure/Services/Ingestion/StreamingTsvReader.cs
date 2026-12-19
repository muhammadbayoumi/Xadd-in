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
 * Line/skip semantics DIFFER from the old ParseTsv — do NOT "restore parity": `skipRows` leading metadata
 * lines are dropped FIRST, the line after them is the header, and whitespace-only lines are skipped (never
 * yielded). The old ParseTsv took line 1 as the header and dropped `skipRows` lines AFTER it, so a source
 * with a title block above its header matched no columns at all and ingested zero rows. BOM handling is the
 * other deliberate change: FromStream builds a StreamReader with byte-order-mark detection, so a UTF-8 BOM is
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
    /// Streams a TSV payload one row at a time. The constructor skips any configured leading metadata rows,
    /// then reads the header line eagerly (exposed as <see cref="Headers"/>); <see cref="ReadDataRows"/>
    /// lazily yields the remaining rows. The underlying reader is forward-only, so ReadDataRows enumerates
    /// the source ONCE. Dispose closes the reader.
    /// </summary>
    public sealed class StreamingTsvReader : IDisposable
    {
        // 64 KB read buffer: fewer syscalls when re-reading a large staged file from local disk than the
        // 1 KB StreamReader default, at negligible memory cost (defect #7 perf note).
        private const int ReadBufferBytes = 64 * 1024;

        private readonly TextReader _reader;
        private bool _disposed;
        private int _linesRead;

        /// <summary>
        /// The sheet row of the row <see cref="ReadDataRows"/> yielded last: its 1-based line in the file,
        /// counting the skipped lines, the header and every blank line it dropped. 0 before the first row.
        /// </summary>
        public int LastRowNumber { get; private set; }

        /// <summary>
        /// The header cells: the line following any skipped rows, split on tab. Empty when the source ran
        /// out of lines before the header was reached.
        /// </summary>
        public string[] Headers { get; }

        /// <summary>
        /// Wraps a TextReader, skips <paramref name="skipRows"/> leading metadata lines, and consumes the
        /// following line as the header. Takes ownership of the reader (disposed by <see cref="Dispose"/>).
        /// Used directly by tests with a StringReader.
        /// </summary>
        public StreamingTsvReader(TextReader reader, int skipRows = 0)
        {
            if (reader == null) throw new ArgumentNullException(nameof(reader));
            if (skipRows < 0) throw new ArgumentOutOfRangeException(nameof(skipRows));
            _reader = reader;

            for (int i = 0; i < skipRows; i++)
            {
                if (_reader.ReadLine() == null)
                {
                    Headers = Array.Empty<string>();
                    return;
                }
                _linesRead++;
            }

            string headerLine = _reader.ReadLine();
            if (headerLine != null) _linesRead++;
            Headers = headerLine == null ? Array.Empty<string>() : headerLine.Split('\t');
        }

        /// <summary>
        /// Builds a UTF-8 reader over <paramref name="stream"/> with BOM detection (so a leading BOM is
        /// stripped) and consumes the header line. This is the production entry point used against a staged
        /// source file. <paramref name="skipRows"/> leading metadata lines are consumed before the header.
        /// When <paramref name="leaveOpen"/> is false (default), disposing this reader also disposes the
        /// stream.
        /// </summary>
        public static StreamingTsvReader FromStream(Stream stream, bool leaveOpen = false, int skipRows = 0)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            if (skipRows < 0) throw new ArgumentOutOfRangeException(nameof(skipRows));

            var sr = new StreamReader(
                stream,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                detectEncodingFromByteOrderMarks: true,
                bufferSize: ReadBufferBytes,
                leaveOpen: leaveOpen);

            return new StreamingTsvReader(sr, skipRows);
        }

        /// <summary>
        /// Lazily yields each post-header data row as its tab-split cells, skipping whitespace-only lines.
        /// Forward-only: enumerate at most once.
        /// </summary>
        public IEnumerable<string[]> ReadDataRows()
        {
            string line;
            while ((line = _reader.ReadLine()) != null)
            {
                _linesRead++;
                if (!string.IsNullOrWhiteSpace(line))
                {
                    LastRowNumber = _linesRead;
                    yield return line.Split('\t');
                }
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
