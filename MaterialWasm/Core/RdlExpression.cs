using System;
using System.Collections.Generic;
using System.Text;

namespace MaterialWasm;

/// <summary>One data row of a report, with one text for each field.</summary>
internal sealed class RdlRow
{
    public RdlRow(string[] cells)
    {
        Cells = cells ?? Array.Empty<string>();
    }

    public string[] Cells { get; }
}

/// <summary>The data a report draws: its rows, its fields and its parameters.</summary>
internal sealed class RdlData
{
    public List<RdlRow> Rows { get; } = new();

    public List<string> Columns { get; set; } = new();

    public Dictionary<string, string> Parameters { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string> ParameterTypes { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, int> FieldLookup { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string ReportName { get; set; } = string.Empty;

    public string Field(RdlRow? row, string name)
    {
        if (row is null || string.IsNullOrEmpty(name)) return string.Empty;
        if (!FieldLookup.TryGetValue(name, out var index))
        {
            index = -1;
            for (var i = 0; i < Columns.Count; i++)
            {
                if (Columns[i].Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    index = i;
                    break;
                }
            }
            FieldLookup[name] = index;
        }
        if (index < 0 || index >= row.Cells.Length) return string.Empty;
        return row.Cells[index] ?? string.Empty;
    }
}

/// <summary>The place an expression reads: its row, its group and its page.</summary>
internal sealed class RdlContext
{
    public RdlContext(RdlData data)
    {
        Data = data;
    }

    public RdlData Data { get; }

    public RdlRow? Row { get; set; }

    public List<RdlRow>? Scope { get; set; }

    public bool InAggregate { get; set; }

    public int Page { get; set; } = 1;

    public int Pages { get; set; } = 1;

    public RdlContext ForAggregate(RdlRow row) => new(Data)
    {
        Row = row,
        Scope = null,
        InAggregate = true,
        Page = Page,
        Pages = Pages,
    };
}

/// <summary>A report value: empty, text, number or true or false.</summary>
internal readonly struct RdlValue
{
    private const byte NullKind = 0;
    private const byte TextKind = 1;
    private const byte NumberKind = 2;
    private const byte BoolKind = 3;

    private RdlValue(byte kind, double number, string? text)
    {
        Kind = kind;
        Number = number;
        Text = text;
    }

    public byte Kind { get; }

    public double Number { get; }

    public string? Text { get; }

    public static RdlValue Null => default;

    public static RdlValue FromText(string? text) => text is null ? Null : new RdlValue(TextKind, 0, text);

    public static RdlValue FromNumber(double value) => new(NumberKind, value, null);

    public static RdlValue FromBool(bool value) => new(BoolKind, value ? 1 : 0, null);

    public bool IsNull => Kind == NullKind;

    public string AsText()
    {
        switch (Kind)
        {
            case TextKind: return Text ?? string.Empty;
            case NumberKind: return RdlFormat.Plain(Number);
            case BoolKind: return Number != 0 ? "True" : "False";
            default: return string.Empty;
        }
    }

    public double AsNumber()
    {
        if (Kind == NumberKind || Kind == BoolKind) return Number;
        if (Kind == TextKind && Numbers.TryNumber((Text ?? string.Empty).Trim(), out var value)) return value;
        return 0d;
    }

    public bool AsBool()
    {
        if (Kind == BoolKind || Kind == NumberKind) return Number != 0;
        if (Kind == TextKind) return string.Equals(Text, "true", StringComparison.OrdinalIgnoreCase);
        return false;
    }

    public bool TryNumber(out double value)
    {
        if (Kind == NumberKind || Kind == BoolKind)
        {
            value = Number;
            return true;
        }
        if (Kind == TextKind && Numbers.TryNumber((Text ?? string.Empty).Trim(), out value)) return true;
        value = 0;
        return false;
    }
}

internal abstract class RdlExprNode
{
    public abstract RdlValue Eval(RdlContext context);
}

internal sealed class RdlLiteralNode : RdlExprNode
{
    private readonly RdlValue _value;

    public RdlLiteralNode(RdlValue value)
    {
        _value = value;
    }

    public override RdlValue Eval(RdlContext context) => _value;
}

internal enum RdlFieldKind : byte
{
    Field,
    Parameter,
    Global,
}

internal sealed class RdlFieldNode : RdlExprNode
{
    public RdlFieldNode(string name, RdlFieldKind kind)
    {
        Name = name;
        Kind = kind;
    }

    public string Name { get; }

    public RdlFieldKind Kind { get; }

    public override RdlValue Eval(RdlContext context)
    {
        if (Kind == RdlFieldKind.Field) return RdlValue.FromText(context.Data.Field(context.Row, Name));

        if (Kind == RdlFieldKind.Parameter)
        {
            if (!context.Data.Parameters.TryGetValue(Name, out var raw)) return RdlValue.Null;
            if (context.Data.ParameterTypes.TryGetValue(Name, out var type))
            {
                if (type.Equals("Boolean", StringComparison.OrdinalIgnoreCase))
                {
                    return RdlValue.FromBool(raw.Equals("true", StringComparison.OrdinalIgnoreCase) || raw == "1");
                }
                if (type.Equals("Integer", StringComparison.OrdinalIgnoreCase))
                {
                    if (Numbers.TryNumber(raw, out var number)) return RdlValue.FromNumber(Math.Round(number));
                }
                else if (type.Equals("Float", StringComparison.OrdinalIgnoreCase) || type.Equals("Decimal", StringComparison.OrdinalIgnoreCase))
                {
                    if (Numbers.TryNumber(raw, out var number)) return RdlValue.FromNumber(number);
                }
            }
            return RdlValue.FromText(raw);
        }

        if (Name.Equals("ReportName", StringComparison.OrdinalIgnoreCase)) return RdlValue.FromText(context.Data.ReportName);
        if (Name.Equals("PageNumber", StringComparison.OrdinalIgnoreCase)) return RdlValue.FromNumber(context.Page);
        if (Name.Equals("TotalPages", StringComparison.OrdinalIgnoreCase)) return RdlValue.FromNumber(context.Pages);
        if (Name.Equals("ExecutionTime", StringComparison.OrdinalIgnoreCase)) return RdlValue.FromText(RdlFormat.Date(DateTime.Now, "yyyy-MM-dd HH:mm:ss"));
        return RdlValue.Null;
    }
}

internal sealed class RdlUnaryNode : RdlExprNode
{
    private readonly string _op;
    private readonly RdlExprNode _operand;

    public RdlUnaryNode(string op, RdlExprNode operand)
    {
        _op = op;
        _operand = operand;
    }

    public override RdlValue Eval(RdlContext context)
    {
        var value = _operand.Eval(context);
        if (_op == "not") return RdlValue.FromBool(!value.AsBool());
        if (_op == "-") return RdlValue.FromNumber(-value.AsNumber());
        return value;
    }
}

internal sealed class RdlBinaryNode : RdlExprNode
{
    private readonly string _op;
    private readonly RdlExprNode _left;
    private readonly RdlExprNode _right;

    public RdlBinaryNode(string op, RdlExprNode left, RdlExprNode right)
    {
        _op = op;
        _left = left;
        _right = right;
    }

    public override RdlValue Eval(RdlContext context)
    {
        if (_op == "and")
        {
            if (!_left.Eval(context).AsBool()) return RdlValue.FromBool(false);
            return RdlValue.FromBool(_right.Eval(context).AsBool());
        }
        if (_op == "or")
        {
            if (_left.Eval(context).AsBool()) return RdlValue.FromBool(true);
            return RdlValue.FromBool(_right.Eval(context).AsBool());
        }

        var a = _left.Eval(context);
        var b = _right.Eval(context);
        switch (_op)
        {
            case "&": return RdlValue.FromText(a.AsText() + b.AsText());
            case "+": return RdlValue.FromNumber(a.AsNumber() + b.AsNumber());
            case "-": return RdlValue.FromNumber(a.AsNumber() - b.AsNumber());
            case "*": return RdlValue.FromNumber(a.AsNumber() * b.AsNumber());
            case "/":
            {
                var divisor = b.AsNumber();
                return RdlValue.FromNumber(divisor == 0 ? 0 : a.AsNumber() / divisor);
            }
            case "mod":
            {
                var divisor = b.AsNumber();
                return RdlValue.FromNumber(divisor == 0 ? 0 : a.AsNumber() % divisor);
            }
            case "=": return RdlValue.FromBool(Compare(a, b) == 0);
            case "<>": return RdlValue.FromBool(Compare(a, b) != 0);
            case "<": return RdlValue.FromBool(Compare(a, b) < 0);
            case ">": return RdlValue.FromBool(Compare(a, b) > 0);
            case "<=": return RdlValue.FromBool(Compare(a, b) <= 0);
            case ">=": return RdlValue.FromBool(Compare(a, b) >= 0);
        }
        return RdlValue.Null;
    }

    private static int Compare(RdlValue a, RdlValue b)
    {
        if (a.TryNumber(out var x) && b.TryNumber(out var y)) return x < y ? -1 : x > y ? 1 : 0;
        return string.Compare(a.AsText(), b.AsText(), StringComparison.Ordinal);
    }
}

internal sealed class RdlCallNode : RdlExprNode
{
    public RdlCallNode(string name, List<RdlExprNode> args)
    {
        Name = name;
        Args = args;
    }

    public string Name { get; }

    public List<RdlExprNode> Args { get; }

    public override RdlValue Eval(RdlContext context) => RdlFunctions.Call(Name, Args, context);
}

/// <summary>The functions an RDLC expression can call.</summary>
internal static class RdlFunctions
{
    public static RdlValue Call(string name, List<RdlExprNode> args, RdlContext context)
    {
        var key = name.ToUpperInvariant();
        switch (key)
        {
            case "SUM": return Aggregate(args, context, 0);
            case "AVG":
            case "AVERAGE": return Aggregate(args, context, 1);
            case "COUNT": return Aggregate(args, context, 2);
            case "COUNTDISTINCT": return Aggregate(args, context, 3);
            case "MIN": return Aggregate(args, context, 4);
            case "MAX": return Aggregate(args, context, 5);
            case "FIRST": return Aggregate(args, context, 6);
            case "LAST": return Aggregate(args, context, 7);
            case "COUNTROWS": return RdlValue.FromNumber(context.Scope is not null ? context.Scope.Count : context.Data.Rows.Count);
            case "IIF":
                if (args.Count >= 3) return args[0].Eval(context).AsBool() ? args[1].Eval(context) : args[2].Eval(context);
                return RdlValue.Null;
            case "ISNOTHING":
            {
                var value = Arg(args, 0, context);
                return RdlValue.FromBool(value.IsNull || value.AsText().Length == 0);
            }
            case "LEN": return RdlValue.FromNumber(Arg(args, 0, context).AsText().Length);
            case "UPPER": return RdlValue.FromText(Arg(args, 0, context).AsText().ToUpperInvariant());
            case "LOWER": return RdlValue.FromText(Arg(args, 0, context).AsText().ToLowerInvariant());
            case "TRIM": return RdlValue.FromText(Arg(args, 0, context).AsText().Trim());
            case "LEFT":
            {
                var text = Arg(args, 0, context).AsText();
                var count = (int)Math.Round(Arg(args, 1, context).AsNumber());
                if (count < 0) count = 0;
                if (count > text.Length) count = text.Length;
                return RdlValue.FromText(text.Substring(0, count));
            }
            case "RIGHT":
            {
                var text = Arg(args, 0, context).AsText();
                var count = (int)Math.Round(Arg(args, 1, context).AsNumber());
                if (count < 0) count = 0;
                if (count > text.Length) count = text.Length;
                return RdlValue.FromText(text.Substring(text.Length - count));
            }
            case "MID":
            {
                var text = Arg(args, 0, context).AsText();
                var start = (int)Math.Round(Arg(args, 1, context).AsNumber()) - 1;
                var count = args.Count > 2 ? (int)Math.Round(Arg(args, 2, context).AsNumber()) : text.Length;
                if (start < 0) start = 0;
                if (start > text.Length) start = text.Length;
                if (count < 0) count = 0;
                if (start + count > text.Length) count = text.Length - start;
                return RdlValue.FromText(text.Substring(start, count));
            }
            case "REPLACE":
            {
                var text = Arg(args, 0, context).AsText();
                var find = Arg(args, 1, context).AsText();
                var repl = Arg(args, 2, context).AsText();
                if (find.Length == 0) return RdlValue.FromText(text);
                return RdlValue.FromText(text.Replace(find, repl));
            }
            case "INSTR":
            {
                var text = Arg(args, 0, context).AsText();
                var find = Arg(args, 1, context).AsText();
                if (find.Length == 0) return RdlValue.FromNumber(1);
                var at = text.IndexOf(find, StringComparison.Ordinal);
                return RdlValue.FromNumber(at < 0 ? 0 : at + 1);
            }
            case "CSTR":
            case "TOSTRING": return RdlValue.FromText(Arg(args, 0, context).AsText());
            case "CINT": return RdlValue.FromNumber(Math.Round(Arg(args, 0, context).AsNumber()));
            case "CDBL":
            case "CDEC": return RdlValue.FromNumber(Arg(args, 0, context).AsNumber());
            case "CBOOL": return RdlValue.FromBool(Arg(args, 0, context).AsBool());
            case "ABS": return RdlValue.FromNumber(Math.Abs(Arg(args, 0, context).AsNumber()));
            case "ROUND": return RdlValue.FromNumber(Math.Round(Arg(args, 0, context).AsNumber()));
            case "FLOOR": return RdlValue.FromNumber(Math.Floor(Arg(args, 0, context).AsNumber()));
            case "CEILING": return RdlValue.FromNumber(Math.Ceiling(Arg(args, 0, context).AsNumber()));
            case "FORMAT":
            {
                var value = Arg(args, 0, context);
                var format = args.Count > 1 ? Arg(args, 1, context).AsText() : string.Empty;
                return RdlValue.FromText(FormatValue(value, format));
            }
            case "FORMATNUMBER":
            {
                var value = Arg(args, 0, context).AsNumber();
                var digits = args.Count > 1 ? (int)Math.Round(Arg(args, 1, context).AsNumber()) : 2;
                if (digits < 0) digits = 0;
                if (digits > 9) digits = 9;
                return RdlValue.FromText(RdlFormat.Number(value, "N" + Numbers.Digits(digits)));
            }
            case "FORMATPERCENT":
            {
                var value = Arg(args, 0, context).AsNumber();
                var digits = args.Count > 1 ? (int)Math.Round(Arg(args, 1, context).AsNumber()) : 2;
                if (digits < 0) digits = 0;
                if (digits > 9) digits = 9;
                return RdlValue.FromText(RdlFormat.Number(value, "P" + Numbers.Digits(digits)));
            }
            case "FORMATDATETIME":
            {
                var text = Arg(args, 0, context).AsText();
                var format = args.Count > 1 ? Arg(args, 1, context).AsText() : "g";
                if (RdlFormat.TryDate(text, out var date)) return RdlValue.FromText(RdlFormat.Date(date, format));
                return RdlValue.FromText(text);
            }
            case "NOW": return RdlValue.FromText(RdlFormat.Date(DateTime.Now, "yyyy-MM-dd HH:mm:ss"));
            case "TODAY": return RdlValue.FromText(RdlFormat.Date(DateTime.Now, "yyyy-MM-dd"));
        }
        return RdlValue.Null;
    }

    private static RdlValue Arg(List<RdlExprNode> args, int index, RdlContext context)
    {
        return index < args.Count ? args[index].Eval(context) : RdlValue.Null;
    }

    private static string FormatValue(RdlValue value, string format)
    {
        if (format.Length == 0) return value.AsText();
        if (value.TryNumber(out var number)) return RdlFormat.Number(number, format);
        var text = value.AsText();
        if (RdlFormat.TryDate(text, out var date))
        {
            var result = RdlFormat.Date(date, format);
            if (result.Length > 0) return result;
        }
        return text;
    }

    private static RdlValue Aggregate(List<RdlExprNode> args, RdlContext context, int mode)
    {
        if (context.InAggregate || args.Count == 0) return RdlValue.Null;

        var rows = context.Scope ?? context.Data.Rows;
        var total = 0d;
        var numbers = 0;
        var min = 0d;
        var max = 0d;
        var textMin = string.Empty;
        var textMax = string.Empty;
        var allNumbers = true;
        var count = 0;
        var first = RdlValue.Null;
        var last = RdlValue.Null;
        var seen = new List<string>();

        for (var i = 0; i < rows.Count; i++)
        {
            var value = args[0].Eval(context.ForAggregate(rows[i]));
            if (value.IsNull) continue;
            first = value;
            last = value;
            count++;

            if (mode == 0 || mode == 1)
            {
                if (value.TryNumber(out var number))
                {
                    total += number;
                    numbers++;
                }
            }
            else if (mode == 3)
            {
                var text = value.AsText();
                var found = false;
                for (var k = 0; k < seen.Count; k++)
                {
                    if (seen[k] == text)
                    {
                        found = true;
                        break;
                    }
                }
                if (!found) seen.Add(text);
            }
            else if (mode == 4 || mode == 5)
            {
                var text = value.AsText();
                if (value.TryNumber(out var number))
                {
                    if (numbers == 0)
                    {
                        min = number;
                        max = number;
                    }
                    else
                    {
                        if (number < min) min = number;
                        if (number > max) max = number;
                    }
                    numbers++;
                }
                else
                {
                    allNumbers = false;
                }
                if (textMin.Length == 0 || string.CompareOrdinal(text, textMin) < 0) textMin = text;
                if (textMax.Length == 0 || string.CompareOrdinal(text, textMax) > 0) textMax = text;
            }
        }

        switch (mode)
        {
            case 0: return RdlValue.FromNumber(total);
            case 1: return numbers > 0 ? RdlValue.FromNumber(total / numbers) : RdlValue.FromNumber(0);
            case 2: return RdlValue.FromNumber(count);
            case 3: return RdlValue.FromNumber(seen.Count);
            case 4: return allNumbers && numbers > 0 ? RdlValue.FromNumber(min) : RdlValue.FromText(textMin);
            case 5: return allNumbers && numbers > 0 ? RdlValue.FromNumber(max) : RdlValue.FromText(textMax);
            case 6: return first;
            case 7: return last;
        }
        return RdlValue.Null;
    }
}

/// <summary>Reads and evaluates the expressions of an RDLC report.</summary>
internal static class RdlExpression
{
    public static string Eval(string? text, RdlContext context)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        if (text![0] != '=') return text;
        var node = Parse(text, 1);
        if (node is null) return string.Empty;
        return node.Eval(context).AsText();
    }

    public static RdlExprNode? ParseText(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        var value = text!.Trim();
        if (value.StartsWith("=", StringComparison.Ordinal)) return Parse(value, 1);
        return new RdlLiteralNode(RdlValue.FromText(text));
    }

    public static RdlExprNode? Parse(string? text, int start)
    {
        if (string.IsNullOrEmpty(text)) return null;
        try
        {
            var tokens = Tokenize(text!, start);
            if (tokens.Count == 0) return null;
            return new Parser(tokens).ReadExpression();
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private enum TokKind : byte
    {
        Ident,
        Text,
        Number,
        Op,
    }

    private sealed class Token
    {
        public TokKind Kind;
        public string Text = string.Empty;
        public double Number;
    }

    private static List<Token> Tokenize(string text, int start)
    {
        var tokens = new List<Token>();
        var i = start;
        while (i < text.Length)
        {
            var c = text[i];
            if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
            {
                i++;
                continue;
            }
            if (c == '"')
            {
                i++;
                var sb = new StringBuilder();
                while (i < text.Length)
                {
                    if (text[i] == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            sb.Append('"');
                            i += 2;
                            continue;
                        }
                        i++;
                        break;
                    }
                    sb.Append(text[i]);
                    i++;
                }
                tokens.Add(new Token { Kind = TokKind.Text, Text = sb.ToString() });
                continue;
            }
            if (char.IsDigit(c) || (c == '.' && i + 1 < text.Length && char.IsDigit(text[i + 1])))
            {
                var startNumber = i;
                while (i < text.Length && char.IsDigit(text[i])) i++;
                if (i < text.Length && text[i] == '.')
                {
                    i++;
                    while (i < text.Length && char.IsDigit(text[i])) i++;
                }
                var raw = text.Substring(startNumber, i - startNumber);
                Numbers.TryNumber(raw, out var number);
                tokens.Add(new Token { Kind = TokKind.Number, Text = raw, Number = number });
                continue;
            }
            if (char.IsLetter(c) || c == '_')
            {
                var startName = i;
                while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_')) i++;
                tokens.Add(new Token { Kind = TokKind.Ident, Text = text.Substring(startName, i - startName) });
                continue;
            }
            if (i + 1 < text.Length)
            {
                var a = text[i];
                var b = text[i + 1];
                if ((a == '<' && (b == '>' || b == '=')) || (a == '>' && b == '='))
                {
                    tokens.Add(new Token { Kind = TokKind.Op, Text = new string(new[] { a, b }) });
                    i += 2;
                    continue;
                }
            }
            if ("+-*/&=<>(),!.".IndexOf(c) >= 0)
            {
                tokens.Add(new Token { Kind = TokKind.Op, Text = c.ToString() });
                i++;
                continue;
            }
            throw new FormatException();
        }
        return tokens;
    }

    private sealed class Parser
    {
        private static readonly Token End = new() { Kind = TokKind.Op, Text = string.Empty };

        private readonly List<Token> _tokens;
        private int _at;

        public Parser(List<Token> tokens)
        {
            _tokens = tokens;
        }

        private bool Done => _at >= _tokens.Count;

        private Token Peek => _at < _tokens.Count ? _tokens[_at] : End;

        private bool IsOp(string op) => !Done && Peek.Kind == TokKind.Op && Peek.Text == op;

        private bool IsIdent(string name) => !Done && Peek.Kind == TokKind.Ident && Peek.Text.Equals(name, StringComparison.OrdinalIgnoreCase);

        private bool TakeOp(string op)
        {
            if (!IsOp(op)) return false;
            _at++;
            return true;
        }

        private bool TakeIdent(string name)
        {
            if (!IsIdent(name)) return false;
            _at++;
            return true;
        }

        private Token NeedIdent()
        {
            if (Done || Peek.Kind != TokKind.Ident) throw new FormatException();
            return _tokens[_at++];
        }

        private void NeedOp(string op)
        {
            if (!TakeOp(op)) throw new FormatException();
        }

        public RdlExprNode ReadExpression() => ReadOr();

        private RdlExprNode ReadOr()
        {
            var left = ReadAnd();
            while (TakeIdent("Or")) left = new RdlBinaryNode("or", left, ReadAnd());
            return left;
        }

        private RdlExprNode ReadAnd()
        {
            var left = ReadNot();
            while (TakeIdent("And")) left = new RdlBinaryNode("and", left, ReadNot());
            return left;
        }

        private RdlExprNode ReadNot()
        {
            if (TakeIdent("Not")) return new RdlUnaryNode("not", ReadNot());
            return ReadComparison();
        }

        private RdlExprNode ReadComparison()
        {
            var left = ReadConcat();
            while (!Done && Peek.Kind == TokKind.Op)
            {
                var op = Peek.Text;
                if (op != "=" && op != "<>" && op != "<" && op != ">" && op != "<=" && op != ">=") break;
                _at++;
                left = new RdlBinaryNode(op, left, ReadConcat());
            }
            return left;
        }

        private RdlExprNode ReadConcat()
        {
            var left = ReadAdditive();
            while (TakeOp("&")) left = new RdlBinaryNode("&", left, ReadAdditive());
            return left;
        }

        private RdlExprNode ReadAdditive()
        {
            var left = ReadMultiplicative();
            while (true)
            {
                if (TakeOp("+")) left = new RdlBinaryNode("+", left, ReadMultiplicative());
                else if (TakeOp("-")) left = new RdlBinaryNode("-", left, ReadMultiplicative());
                else break;
            }
            return left;
        }

        private RdlExprNode ReadMultiplicative()
        {
            var left = ReadUnary();
            while (true)
            {
                if (TakeOp("*")) left = new RdlBinaryNode("*", left, ReadUnary());
                else if (TakeOp("/")) left = new RdlBinaryNode("/", left, ReadUnary());
                else if (TakeIdent("Mod")) left = new RdlBinaryNode("mod", left, ReadUnary());
                else break;
            }
            return left;
        }

        private RdlExprNode ReadUnary()
        {
            if (TakeOp("-")) return new RdlUnaryNode("-", ReadUnary());
            if (TakeOp("+")) return ReadUnary();
            return ReadPrimary();
        }

        private RdlExprNode ReadPrimary()
        {
            if (Done) throw new FormatException();
            var token = _tokens[_at];
            if (token.Kind == TokKind.Number)
            {
                _at++;
                return new RdlLiteralNode(RdlValue.FromNumber(token.Number));
            }
            if (token.Kind == TokKind.Text)
            {
                _at++;
                return new RdlLiteralNode(RdlValue.FromText(token.Text));
            }
            if (token.Kind == TokKind.Op && token.Text == "(")
            {
                _at++;
                var inner = ReadOr();
                NeedOp(")");
                return inner;
            }
            if (token.Kind == TokKind.Ident)
            {
                _at++;
                var name = token.Text;
                if (name.Equals("True", StringComparison.OrdinalIgnoreCase)) return new RdlLiteralNode(RdlValue.FromBool(true));
                if (name.Equals("False", StringComparison.OrdinalIgnoreCase)) return new RdlLiteralNode(RdlValue.FromBool(false));
                if (name.Equals("Nothing", StringComparison.OrdinalIgnoreCase)) return new RdlLiteralNode(RdlValue.Null);

                if (TakeOp("!"))
                {
                    var member = NeedIdent().Text;
                    if (TakeOp(".")) NeedIdent();
                    return Qualifier(name, member);
                }

                if (IsOp("("))
                {
                    if (name.Equals("Fields", StringComparison.OrdinalIgnoreCase) || name.Equals("Parameters", StringComparison.OrdinalIgnoreCase))
                    {
                        _at++;
                        var member = NeedIdent().Text;
                        NeedOp(")");
                        if (TakeOp(".")) NeedIdent();
                        return Qualifier(name, member);
                    }

                    _at++;
                    var args = new List<RdlExprNode>();
                    if (!TakeOp(")"))
                    {
                        while (true)
                        {
                            args.Add(ReadOr());
                            if (TakeOp(",")) continue;
                            NeedOp(")");
                            break;
                        }
                    }
                    return new RdlCallNode(name, args);
                }

                return new RdlLiteralNode(RdlValue.Null);
            }
            throw new FormatException();
        }

        private static RdlExprNode Qualifier(string qualifier, string member)
        {
            if (qualifier.Equals("Fields", StringComparison.OrdinalIgnoreCase)) return new RdlFieldNode(member, RdlFieldKind.Field);
            if (qualifier.Equals("Parameters", StringComparison.OrdinalIgnoreCase)) return new RdlFieldNode(member, RdlFieldKind.Parameter);
            if (qualifier.Equals("Globals", StringComparison.OrdinalIgnoreCase)) return new RdlFieldNode(member, RdlFieldKind.Global);
            return new RdlLiteralNode(RdlValue.Null);
        }
    }
}
