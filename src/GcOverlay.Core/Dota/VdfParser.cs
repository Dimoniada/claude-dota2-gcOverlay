using System.Text;

namespace GcOverlay.Core.Dota;

/// <summary>Minimal parser for Valve KeyValues text (libraryfolders.vdf and similar).</summary>
public static class VdfParser
{
    /// <exception cref="FormatException">Unbalanced braces, a key without a value, or an unterminated string.</exception>
    public static VdfNode Parse(string text)
    {
        var reader = new Reader(text);
        var root = ParseBlock(reader, isRoot: true);
        return new VdfNode(null, root);
    }

    private static Dictionary<string, VdfNode> ParseBlock(Reader reader, bool isRoot)
    {
        var children = new Dictionary<string, VdfNode>(StringComparer.OrdinalIgnoreCase);
        while (true)
        {
            var token = reader.Next();
            if (token is null)
            {
                if (isRoot)
                {
                    return children;
                }

                throw new FormatException("Unexpected end of text: a '{' block is not closed.");
            }

            if (token.Kind == TokenKind.Close)
            {
                if (isRoot)
                {
                    throw new FormatException("Unexpected '}' with no open block.");
                }

                return children;
            }

            if (token.Kind == TokenKind.Open)
            {
                throw new FormatException("Unexpected '{' where a key was expected.");
            }

            var value = reader.Next() ?? throw new FormatException($"Key '{token.Text}' has no value.");
            children[token.Text] = value.Kind switch
            {
                TokenKind.String => VdfNode.Leaf(value.Text),
                TokenKind.Open => new VdfNode(null, ParseBlock(reader, isRoot: false)),
                _ => throw new FormatException($"Key '{token.Text}' is followed by '}}'."),
            };
        }
    }

    private enum TokenKind { String, Open, Close }

    private sealed record Token(TokenKind Kind, string Text);

    private sealed class Reader(string text)
    {
        private int _pos;

        public Token? Next()
        {
            SkipWhitespaceAndComments();
            if (_pos >= text.Length)
            {
                return null;
            }

            var c = text[_pos];
            switch (c)
            {
                case '{':
                    _pos++;
                    return new Token(TokenKind.Open, "{");
                case '}':
                    _pos++;
                    return new Token(TokenKind.Close, "}");
                case '"':
                    return new Token(TokenKind.String, ReadQuoted());
                default:
                    return new Token(TokenKind.String, ReadBare());
            }
        }

        private void SkipWhitespaceAndComments()
        {
            while (_pos < text.Length)
            {
                if (char.IsWhiteSpace(text[_pos]))
                {
                    _pos++;
                }
                else if (text[_pos] == '/' && _pos + 1 < text.Length && text[_pos + 1] == '/')
                {
                    while (_pos < text.Length && text[_pos] != '\n')
                    {
                        _pos++;
                    }
                }
                else
                {
                    return;
                }
            }
        }

        private string ReadQuoted()
        {
            _pos++; // opening quote
            var sb = new StringBuilder();
            while (_pos < text.Length)
            {
                var c = text[_pos++];
                if (c == '"')
                {
                    return sb.ToString();
                }

                if (c == '\\' && _pos < text.Length)
                {
                    var escaped = text[_pos++];
                    sb.Append(escaped switch
                    {
                        'n' => '\n',
                        't' => '\t',
                        _ => escaped,
                    });
                }
                else
                {
                    sb.Append(c);
                }
            }

            throw new FormatException("Unterminated quoted string.");
        }

        private string ReadBare()
        {
            var start = _pos;
            while (_pos < text.Length && !char.IsWhiteSpace(text[_pos]) && text[_pos] is not ('{' or '}' or '"'))
            {
                _pos++;
            }

            return text[start.._pos];
        }
    }
}
