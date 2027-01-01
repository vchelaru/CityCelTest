using System.Text;

namespace Stories;

/// <summary>Reads a table as spreadsheet programs save it: a cell with a comma, a quote or a line break in it stands in quotes, and a quote in there is written twice.</summary>
static class Csv
{
    /// <summary>The rows with their numbers in the spreadsheet, from 1. Where the comma is for decimals, programs write semicolons between the cells: the first row tells.</summary>
    public static IEnumerable<(int Number, string[] Cells)> Read(string text)
    {
        text = text.TrimStart('\uFEFF').ReplaceLineEndings("\n");
        char between = text.Split('\n')[0] is var head && head.Contains(';') && !head.Contains(',') ? ';' : ',';
        var cells = new List<string>();
        var cell = new StringBuilder();
        int number = 1;
        bool quoted = false;
        for (int i = 0; i <= text.Length; i++)
        {
            char c = i < text.Length ? text[i] : '\n';
            if (quoted)
            {
                if (i == text.Length) throw new FormatException($"row {number}: a cell begins with a quote and has none at its end");
                if (c != '"') cell.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else quoted = false;
            }
            else if (c == '"' && cell.Length == 0) quoted = true;
            else if (c == between || c == '\n')
            {
                cells.Add(cell.ToString().Trim());
                cell.Clear();
                if (c != '\n') continue;
                yield return (number++, cells.ToArray());
                cells.Clear();
            }
            else cell.Append(c);
        }
    }
}
