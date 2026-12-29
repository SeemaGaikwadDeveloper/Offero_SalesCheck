using System.Text;

namespace Offero.Connectors.AffiliateFeed;

/// <summary>
/// Minimal RFC 4180 reader: quoted fields, doubled quotes, delimiters and line breaks inside quotes.
/// The delimiter (comma, semicolon, tab or pipe) is detected from the header line.
/// </summary>
internal sealed class CsvReader(TextReader reader)
{
    private static readonly char[] Candidates = [',', ';', '\t', '|'];

    public char Delimiter { get; private set; } = ',';

    public IReadOnlyList<string>? ReadHeader()
    {
        var first = ReadRecord(detect: true);
        if (first is null)
        {
            return null;
        }
        if (first.Count > 0 && first[0].Length > 0 && first[0][0] == '\uFEFF')
        {
            first[0] = first[0][1..]; // UTF-8 BOM
        }
        return first;
    }

    public List<string>? ReadRecord() => ReadRecord(detect: false);

    private List<string>? ReadRecord(bool detect)
    {
        string? line;
        do
        {
            line = reader.ReadLine();
            if (line is null)
            {
                return null;
            }
        } while (line.Length == 0);

        if (detect)
        {
            Delimiter = DetectDelimiter(line);
        }

        var fields = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var i = 0;
        while (true)
        {
            if (i >= line.Length)
            {
                if (inQuotes)
                {
                    var next = reader.ReadLine();
                    if (next is null)
                    {
                        break; // unterminated quote at end of file: keep what we have
                    }
                    field.Append('\n');
                    line = next;
                    i = 0;
                    continue;
                }
                break;
            }

            var c = line[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        field.Append('"');
                        i += 2;
                        continue;
                    }
                    inQuotes = false;
                }
                else
                {
                    field.Append(c);
                }
            }
            else if (c == '"' && field.Length == 0)
            {
                inQuotes = true;
            }
            else if (c == Delimiter)
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else
            {
                field.Append(c);
            }
            i++;
        }
        fields.Add(field.ToString());
        return fields;
    }

    internal static char DetectDelimiter(string headerLine)
    {
        var best = ',';
        var bestCount = 0;
        foreach (var candidate in Candidates)
        {
            var count = 0;
            var quoted = false;
            foreach (var ch in headerLine)
            {
                if (ch == '"') quoted = !quoted;
                else if (!quoted && ch == candidate) count++;
            }
            if (count > bestCount)
            {
                best = candidate;
                bestCount = count;
            }
        }
        return best;
    }
}
