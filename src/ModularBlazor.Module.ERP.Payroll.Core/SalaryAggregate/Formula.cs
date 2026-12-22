using System.Globalization;

namespace ModularBlazor.Module.ERP.Payroll.Core.SalaryAggregate;

/// <summary>
/// A small arithmetic language for salary components: numbers, the codes of other components, + - * /, brackets, a minus sign, and MIN(a, b) / MAX(a, b).
/// For example <c>BASIC * 0.1 + 200</c> or <c>MIN(BASIC * 0.25, 1500)</c>. It is parsed by hand and calculated with decimals; nothing is compiled or run, so a
/// formula cannot do anything but arithmetic.
/// </summary>
public sealed class Formula
{
    public const int MaxLength = 500;
    private const int MaxDepth = 30;

    private abstract record Node;
    private sealed record Num(decimal Value) : Node;
    private sealed record Var(string Name) : Node;
    private sealed record Neg(Node Inner) : Node;
    private sealed record Bin(char Op, Node Left, Node Right) : Node;
    private sealed record Call(string Name, Node A, Node B) : Node;

    private readonly Node _root;

    private Formula(string text, Node root)
    {
        Text = text;
        _root = root;
    }

    /// <summary>The formula as typed, trimmed.</summary>
    public string Text { get; }

    /// <summary>The component codes the formula uses.</summary>
    public IReadOnlySet<string> Variables
    {
        get
        {
            var set = new HashSet<string>();
            Collect(_root, set);
            return set;
        }
    }

    /// <exception cref="DomainException">The formula is not valid; the message says where.</exception>
    public static Formula Parse(string? text)
    {
        var source = text?.Trim() ?? "";
        if (source.Length == 0) throw new DomainException("A formula is needed.");
        if (source.Length > MaxLength) throw new DomainException($"A formula is at most {MaxLength} characters.");
        var parser = new Parser(source);
        var root = parser.ParseAll();
        return new Formula(source, root);
    }

    /// <summary>The value, with each code's amount from <paramref name="value"/>.</summary>
    /// <exception cref="DomainException">A division by zero, or a number too large.</exception>
    public decimal Evaluate(Func<string, decimal> value)
    {
        try
        {
            return Eval(_root, value);
        }
        catch (OverflowException)
        {
            throw new DomainException($"The formula {Text} gives a number that is too large.");
        }
    }

    private decimal Eval(Node node, Func<string, decimal> value) => node switch
    {
        Num n => n.Value,
        Var v => value(v.Name),
        Neg g => -Eval(g.Inner, value),
        Bin b => Binary(b, value),
        Call c => c.Name == "MIN" ? Math.Min(Eval(c.A, value), Eval(c.B, value)) : Math.Max(Eval(c.A, value), Eval(c.B, value)),
        _ => throw new InvalidOperationException()
    };

    private decimal Binary(Bin b, Func<string, decimal> value)
    {
        var left = Eval(b.Left, value);
        var right = Eval(b.Right, value);
        return b.Op switch
        {
            '+' => left + right,
            '-' => left - right,
            '*' => left * right,
            _ => right == 0 ? throw new DomainException($"The formula {Text} divides by zero.") : left / right
        };
    }

    private static void Collect(Node node, HashSet<string> into)
    {
        switch (node)
        {
            case Var v: into.Add(v.Name); break;
            case Neg g: Collect(g.Inner, into); break;
            case Bin b: Collect(b.Left, into); Collect(b.Right, into); break;
            case Call c: Collect(c.A, into); Collect(c.B, into); break;
        }
    }

    private sealed class Parser(string source)
    {
        private int _at;
        private int _depth;

        public Node ParseAll()
        {
            var node = Expression();
            Skip();
            if (_at < source.Length) throw Error($"Unexpected '{source[_at]}'");
            return node;
        }

        private DomainException Error(string what) => new($"The formula is not valid at position {_at + 1}: {what}.");

        private void Skip()
        {
            while (_at < source.Length && char.IsWhiteSpace(source[_at])) _at++;
        }

        private bool Take(char c)
        {
            Skip();
            if (_at < source.Length && source[_at] == c) { _at++; return true; }
            return false;
        }

        private Node Expression()
        {
            var left = Term();
            while (true)
            {
                if (Take('+')) left = new Bin('+', left, Term());
                else if (Take('-')) left = new Bin('-', left, Term());
                else return left;
            }
        }

        private Node Term()
        {
            var left = Unary();
            while (true)
            {
                if (Take('*')) left = new Bin('*', left, Unary());
                else if (Take('/')) left = new Bin('/', left, Unary());
                else return left;
            }
        }

        private Node Unary() => Take('-') ? new Neg(Nested(Unary)) : Primary();

        private Node Nested(Func<Node> inner)
        {
            if (++_depth > MaxDepth) throw Error("it is nested too deeply");
            try { return inner(); }
            finally { _depth--; }
        }

        private Node Primary()
        {
            Skip();
            if (_at >= source.Length) throw Error("the formula ends too soon");
            var c = source[_at];
            if (c == '(')
            {
                _at++;
                var inner = Nested(Expression);
                if (!Take(')')) throw Error("a closing bracket is missing");
                return inner;
            }
            if (char.IsAsciiDigit(c) || c == '.') return Number();
            if (char.IsAsciiLetter(c)) return Name();
            throw Error($"unexpected '{c}'");
        }

        private Node Number()
        {
            var start = _at;
            while (_at < source.Length && (char.IsAsciiDigit(source[_at]) || source[_at] == '.')) _at++;
            return decimal.TryParse(source.AsSpan(start, _at - start), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n)
                ? new Num(n)
                : throw Error("a number is not valid");
        }

        private Node Name()
        {
            var start = _at;
            while (_at < source.Length && (char.IsAsciiLetterOrDigit(source[_at]) || source[_at] == '_')) _at++;
            var name = source[start.._at].ToUpperInvariant();
            if (!Take('(')) return new Var(name);
            if (name is not ("MIN" or "MAX")) throw Error($"{name} is not a function (MIN and MAX are)");
            var a = Nested(Expression);
            if (!Take(',')) throw Error($"{name} needs two values separated by a comma");
            var b = Nested(Expression);
            if (!Take(')')) throw Error("a closing bracket is missing");
            return new Call(name, a, b);
        }
    }
}
