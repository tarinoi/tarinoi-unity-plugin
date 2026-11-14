using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Tarinoi.Expressions
{
    enum TokenKind
    {
        Path,
        Number,
        String,
        Operator,
        Not,
        LParen,
        RParen,
        Comma,
    }

    readonly struct Token
    {
        public readonly TokenKind Kind;
        public readonly string Text;
        public readonly double Number;
        public readonly string StringValue;
        public readonly int From;
        public readonly int To;

        public Token(TokenKind kind, string text, int from, int to, double number = 0, string stringValue = null)
        {
            Kind = kind;
            Text = text;
            From = from;
            To = to;
            Number = number;
            StringValue = stringValue;
        }

        public override string ToString() => Text;
    }

    /// <summary>
    /// Turns an expression string into tokens.
    /// </summary>
    /// <remarks>
    /// The tokens of "Writing your own integration" §5.1: references (dotted paths, and
    /// <c>Card.&lt;document id&gt;</c>, whose id may contain <c>-</c>), unsigned numbers,
    /// strings in either quote with <c>\</c> escapes, the binary operators, <c>!</c>,
    /// parentheses and commas. A <c>-</c> before a number is joined to it by the parser,
    /// not here, so <c>a -1</c> still reads as a subtraction.
    /// </remarks>
    static class ExpressionLexer
    {
        /// <summary>Operator tokens, longest first so <c>&lt;=</c> is never read as <c>&lt;</c>.</summary>
        static readonly string[] Operators =
            { "??", "||", "&&", "==", "!=", "<=", ">=", "<", ">", "+", "-", "*", "/", "%" };

        /// <summary>Tokenizes an expression; returns the first error, or null.</summary>
        public static string Tokenize(string expr, out List<Token> tokens)
        {
            tokens = new List<Token>();
            var i = 0;
            while (i < expr.Length)
            {
                var c = expr[i];
                if (char.IsWhiteSpace(c))
                {
                    i++;
                    continue;
                }

                if (c == '(' || c == ')' || c == ',')
                {
                    var kind = c == '(' ? TokenKind.LParen : c == ')' ? TokenKind.RParen : TokenKind.Comma;
                    tokens.Add(new Token(kind, c.ToString(), i, i + 1));
                    i++;
                    continue;
                }

                var op = OperatorAt(expr, i);
                if (op != null)
                {
                    tokens.Add(new Token(TokenKind.Operator, op, i, i + op.Length));
                    i += op.Length;
                    continue;
                }

                if (c == '!')
                {
                    tokens.Add(new Token(TokenKind.Not, "!", i, i + 1));
                    i++;
                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    var end = ReadString(expr, i, out var value, out var terminated);
                    if (!terminated)
                    {
                        return "unterminated string";
                    }

                    tokens.Add(new Token(TokenKind.String, expr.Substring(i, end - i), i, end, 0, value));
                    i = end;
                    continue;
                }

                if (IsDigit(c))
                {
                    var end = i;
                    while (end < expr.Length && IsDigit(expr[end]))
                    {
                        end++;
                    }

                    if (end + 1 < expr.Length && expr[end] == '.' && IsDigit(expr[end + 1]))
                    {
                        end++;
                        while (end < expr.Length && IsDigit(expr[end]))
                        {
                            end++;
                        }
                    }

                    var text = expr.Substring(i, end - i);
                    tokens.Add(new Token(TokenKind.Number, text, i, end,
                        double.Parse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture)));
                    i = end;
                    continue;
                }

                if (string.CompareOrdinal(expr, i, "Card.", 0, 5) == 0)
                {
                    // A card is named by its document id, which may contain "-".
                    var end = i + 5;
                    while (end < expr.Length && (IsWord(expr[end]) || expr[end] == '-'))
                    {
                        end++;
                    }

                    tokens.Add(new Token(TokenKind.Path, expr.Substring(i, end - i), i, end));
                    i = end;
                    continue;
                }

                if (IsWordStart(c))
                {
                    var end = i;
                    while (end < expr.Length && (IsWord(expr[end]) || expr[end] == '.'))
                    {
                        end++;
                    }

                    tokens.Add(new Token(TokenKind.Path, expr.Substring(i, end - i), i, end));
                    i = end;
                    continue;
                }

                return $"unexpected character '{c}'";
            }

            return null;
        }

        static string OperatorAt(string expr, int i)
        {
            foreach (var op in Operators)
            {
                if (string.CompareOrdinal(expr, i, op, 0, op.Length) == 0 && i + op.Length <= expr.Length)
                {
                    return op;
                }
            }

            return null;
        }

        static int ReadString(string expr, int from, out string value, out bool terminated)
        {
            var quote = expr[from];
            var sb = new StringBuilder();
            var j = from + 1;
            while (j < expr.Length)
            {
                var c = expr[j];
                if (c == quote)
                {
                    value = sb.ToString();
                    terminated = true;
                    return j + 1;
                }

                if (c == '\\' && j + 1 < expr.Length)
                {
                    var next = expr[j + 1];
                    sb.Append(next == 'n' ? '\n' : next == 't' ? '\t' : next);
                    j += 2;
                    continue;
                }

                sb.Append(c);
                j++;
            }

            value = sb.ToString();
            terminated = false;
            return expr.Length;
        }

        static bool IsDigit(char c) => c >= '0' && c <= '9';

        static bool IsWordStart(char c) =>
            c == '_' || c == '$' || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');

        static bool IsWord(char c) => IsWordStart(c) || IsDigit(c);
    }
}
