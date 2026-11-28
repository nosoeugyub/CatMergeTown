namespace CatMergeTown.Data
{
    public enum IssueSeverity
    {
        Error,
        Warning,
    }

    /// <summary>데이터 로드·검증 중 발견한 문제 1건. Line = CSV 파일 줄 번호 (머리글 = 1행).</summary>
    public sealed class DataIssue
    {
        public readonly IssueSeverity Severity;
        public readonly string Table;
        public readonly int Line;
        public readonly string Column;
        public readonly string Message;

        public DataIssue(IssueSeverity severity, string table, int line, string column, string message)
        {
            Severity = severity;
            Table = table;
            Line = line;
            Column = column;
            Message = message;
        }

        public override string ToString()
        {
            string where = Line > 0 ? $"{Table} {Line}행" : Table;
            string col = string.IsNullOrEmpty(Column) ? "" : $" [{Column}]";
            return $"[CatMergeTown 데이터] {where}{col}: {Message}";
        }
    }
}
