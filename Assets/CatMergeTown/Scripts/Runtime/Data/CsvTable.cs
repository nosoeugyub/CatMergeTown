using System;
using System.Collections.Generic;
using System.Text;

namespace CatMergeTown.Data
{
    /// <summary>CSV 한 행. Line = 파일 안의 줄 번호 (1부터, 머리글이 1행).</summary>
    public sealed class CsvRow
    {
        public readonly int Line;
        private readonly string[] _cells;
        private readonly CsvTable _table;

        internal CsvRow(CsvTable table, int line, string[] cells)
        {
            _table = table;
            Line = line;
            _cells = cells;
        }

        /// <summary>열 이름으로 값을 읽는다. 열이 없거나 칸이 비었으면 빈 문자열.</summary>
        public string Get(string column)
        {
            int idx = _table.ColumnIndex(column);
            if (idx < 0 || idx >= _cells.Length) return string.Empty;
            return _cells[idx];
        }
    }

    /// <summary>
    /// 아주 단순한 CSV 파서 (RFC 4180 따옴표 규칙, BOM·CRLF 허용, 빈 줄 무시).
    /// 첫 번째 비어 있지 않은 줄을 머리글로 쓴다.
    /// </summary>
    public sealed class CsvTable
    {
        public readonly string Name;
        public string[] Header { get; private set; } = Array.Empty<string>();
        public int HeaderLine { get; private set; }
        public readonly List<CsvRow> Rows = new List<CsvRow>();

        private readonly Dictionary<string, int> _columns =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        private CsvTable(string name)
        {
            Name = name;
        }

        public int ColumnIndex(string column) =>
            _columns.TryGetValue(column, out int idx) ? idx : -1;

        public bool HasColumn(string column) => _columns.ContainsKey(column);

        public static CsvTable Parse(string name, string text)
        {
            var table = new CsvTable(name);
            if (string.IsNullOrEmpty(text)) return table;

            bool headerDone = false;
            foreach (var (line, cells) in ReadRecords(text))
            {
                bool allEmpty = true;
                foreach (var c in cells)
                {
                    if (c.Length > 0) { allEmpty = false; break; }
                }
                if (allEmpty) continue;

                if (!headerDone)
                {
                    headerDone = true;
                    table.Header = cells;
                    table.HeaderLine = line;
                    for (int i = 0; i < cells.Length; i++)
                    {
                        if (cells[i].Length > 0 && !table._columns.ContainsKey(cells[i]))
                            table._columns.Add(cells[i], i);
                    }
                    continue;
                }

                table.Rows.Add(new CsvRow(table, line, cells));
            }
            return table;
        }

        /// <summary>레코드 단위로 읽는다. 반환하는 줄 번호는 레코드가 시작한 줄.</summary>
        private static IEnumerable<(int line, string[] cells)> ReadRecords(string text)
        {
            int pos = 0;
            if (text.Length > 0 && text[0] == '﻿') pos = 1;

            int line = 1;
            var cells = new List<string>();
            var cell = new StringBuilder();
            bool inQuotes = false;
            int recordLine = 1;

            while (pos < text.Length)
            {
                char ch = text[pos];
                if (inQuotes)
                {
                    if (ch == '"')
                    {
                        if (pos + 1 < text.Length && text[pos + 1] == '"')
                        {
                            cell.Append('"');
                            pos += 2;
                            continue;
                        }
                        inQuotes = false;
                        pos++;
                        continue;
                    }
                    if (ch == '\n') line++;
                    cell.Append(ch);
                    pos++;
                    continue;
                }

                switch (ch)
                {
                    case '"':
                        inQuotes = true;
                        pos++;
                        break;
                    case ',':
                        cells.Add(cell.ToString().Trim());
                        cell.Clear();
                        pos++;
                        break;
                    case '\r':
                        pos++;
                        break;
                    case '\n':
                        cells.Add(cell.ToString().Trim());
                        cell.Clear();
                        yield return (recordLine, cells.ToArray());
                        cells.Clear();
                        line++;
                        recordLine = line;
                        pos++;
                        break;
                    default:
                        cell.Append(ch);
                        pos++;
                        break;
                }
            }

            if (cell.Length > 0 || cells.Count > 0)
            {
                cells.Add(cell.ToString().Trim());
                yield return (recordLine, cells.ToArray());
            }
        }
    }
}
