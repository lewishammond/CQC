using System;
using System.Collections.Generic;
using System.Globalization;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.AI
{
    /// <summary>A problem in a formula, pointing at the characters responsible.</summary>
    public readonly struct FormulaDiagnostic
    {
        public FormulaDiagnostic(string message, int column, int length)
        {
            Message = message;
            Column = column;
            Length = length;
        }

        public string Message { get; }
        /// <summary>0-based character position.</summary>
        public int Column { get; }
        public int Length { get; }

        public override string ToString() => $"{Message} (at character {Column + 1})";
    }

    /// <summary>
    /// A compiled formula. Every name that isn't a function or constant becomes an input port (<see cref="Inputs"/>),
    /// pushed by <see cref="OpCode.Slot"/> in <see cref="Program"/> and replaced by the wired value when the brain
    /// is built.
    /// </summary>
    public sealed class CompiledFormula
    {
        public CompiledFormula(Instr[] program, string[] inputs)
        {
            Program = program;
            Inputs = inputs;
        }

        public Instr[] Program { get; }
        public string[] Inputs { get; }
    }

    /// <summary>
    /// The designer formula language: numbers, named inputs, <c>+ - * / %</c>, comparisons
    /// (<c>&lt; &gt; &lt;= &gt;= == !=</c>), <c>&amp;&amp; || !</c>, parentheses and the functions in
    /// <see cref="Functions"/>. Comparisons give 1 (true) or 0 (false). Dividing by zero gives 0.
    /// </summary>
    public static class Formula
    {
        public const int MaxInputs = 8;

        /// <summary>Every function, with its argument count and a one-line description for help text.</summary>
        [NoAutoStaticsCleanup]
        public static readonly IReadOnlyList<(string name, int arity, OpCode op, string help)> Functions = new[] {
            ("min", 2, OpCode.Min, "min(a, b) — the smaller of a and b"),
            ("max", 2, OpCode.Max, "max(a, b) — the larger of a and b"),
            ("clamp", 3, OpCode.Clamp, "clamp(x, low, high) — x kept between low and high"),
            ("clamp01", 1, OpCode.Clamp01, "clamp01(x) — x kept between 0 and 1"),
            ("saturate", 1, OpCode.Clamp01, "saturate(x) — same as clamp01"),
            ("abs", 1, OpCode.Abs, "abs(x) — x without its sign"),
            ("sign", 1, OpCode.Sign, "sign(x) — -1, 0 or 1"),
            ("floor", 1, OpCode.Floor, "floor(x) — round down"),
            ("ceil", 1, OpCode.Ceil, "ceil(x) — round up"),
            ("round", 1, OpCode.Round, "round(x) — round to nearest"),
            ("sqrt", 1, OpCode.Sqrt, "sqrt(x) — square root (0 for negatives)"),
            ("pow", 2, OpCode.Pow, "pow(x, p) — x to the power p"),
            ("exp", 1, OpCode.Exp, "exp(x) — e to the power x"),
            ("log", 1, OpCode.Log, "log(x) — natural logarithm (0 for x ≤ 0)"),
            ("sin", 1, OpCode.Sin, "sin(x) — sine, x in radians"),
            ("cos", 1, OpCode.Cos, "cos(x) — cosine, x in radians"),
            ("lerp", 3, OpCode.Lerp, "lerp(a, b, t) — a when t is 0, b when t is 1"),
            ("invlerp", 3, OpCode.InverseLerp, "invlerp(a, b, x) — where x sits between a (0) and b (1)"),
            ("remap", 5, OpCode.Remap, "remap(x, fromLow, fromHigh, toLow, toHigh) — rescale x to a new range"),
            ("step", 2, OpCode.Step, "step(edge, x) — 1 when x ≥ edge, otherwise 0"),
            ("smoothstep", 3, OpCode.SmoothStep, "smoothstep(a, b, x) — smooth 0→1 as x goes from a to b"),
            ("if", 3, OpCode.If, "if(condition, then, otherwise) — then when condition is true (> 0.5)"),
        };

        [NoAutoStaticsCleanup]
        private static readonly IReadOnlyDictionary<string, float> Constants = new Dictionary<string, float> {
            { "pi", MathF.PI }, { "e", MathF.E }, { "true", 1f }, { "false", 0f },
        };

        /// <summary>Compiles <paramref name="source"/>; returns null and fills <paramref name="diagnostics"/> on errors.</summary>
        public static CompiledFormula Compile(string source, List<FormulaDiagnostic> diagnostics)
        {
            var parser = new Parser(source ?? string.Empty, diagnostics);
            return parser.Parse();
        }

        private enum TokenKind { Number, Name, Operator, LeftParen, RightParen, Comma, End }

        private readonly struct Token
        {
            public Token(TokenKind kind, string text, int column, float number = 0f)
            {
                Kind = kind;
                Text = text;
                Column = column;
                Number = number;
            }

            public TokenKind Kind { get; }
            public string Text { get; }
            public int Column { get; }
            public float Number { get; }
        }

        private sealed class Parser
        {
            private readonly string source;
            private readonly List<FormulaDiagnostic> diagnostics;
            private readonly List<Token> tokens = new();
            private readonly List<Instr> output = new();
            private readonly List<string> inputs = new();
            private int position;
            private bool failed;

            public Parser(string source, List<FormulaDiagnostic> diagnostics)
            {
                this.source = source;
                this.diagnostics = diagnostics;
            }

            public CompiledFormula Parse()
            {
                Tokenize();
                if (failed)
                    return null;
                if (tokens[0].Kind == TokenKind.End) {
                    Error("The formula is empty.", 0, 0);
                    return null;
                }

                ParseExpression(0);
                if (!failed && Peek.Kind != TokenKind.End)
                    Error($"Unexpected '{Peek.Text}'.", Peek.Column, Peek.Text.Length);
                if (failed)
                    return null;

                var program = output.ToArray();
                if (UtilityVM.MeasureStack(program) is var depth && (depth < 0 || depth > UtilityVM.MaxStack)) {
                    Error("The formula is too deeply nested.", 0, source.Length);
                    return null;
                }
                return new CompiledFormula(program, inputs.ToArray());
            }

            private Token Peek => tokens[position];

            private Token Next() => tokens[position++];

            private void Error(string message, int column, int length)
            {
                failed = true;
                diagnostics?.Add(new FormulaDiagnostic(message, column, Math.Max(1, length)));
            }

            private void Tokenize()
            {
                int i = 0;
                while (i < source.Length) {
                    char c = source[i];
                    if (char.IsWhiteSpace(c)) {
                        i++;
                        continue;
                    }

                    int start = i;
                    if (char.IsDigit(c) || (c == '.' && i + 1 < source.Length && char.IsDigit(source[i + 1]))) {
                        while (i < source.Length && (char.IsDigit(source[i]) || source[i] == '.'))
                            i++;
                        var text = source.Substring(start, i - start);
                        if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float number)) {
                            Error($"'{text}' is not a number.", start, text.Length);
                            return;
                        }
                        tokens.Add(new Token(TokenKind.Number, text, start, number));
                        continue;
                    }

                    if (char.IsLetter(c) || c == '_') {
                        while (i < source.Length && (char.IsLetterOrDigit(source[i]) || source[i] == '_'))
                            i++;
                        tokens.Add(new Token(TokenKind.Name, source.Substring(start, i - start), start));
                        continue;
                    }

                    switch (c) {
                        case '(': tokens.Add(new Token(TokenKind.LeftParen, "(", i++)); continue;
                        case ')': tokens.Add(new Token(TokenKind.RightParen, ")", i++)); continue;
                        case ',': tokens.Add(new Token(TokenKind.Comma, ",", i++)); continue;
                    }

                    string two = i + 1 < source.Length ? source.Substring(i, 2) : null;
                    if (two is "<=" or ">=" or "==" or "!=" or "&&" or "||") {
                        tokens.Add(new Token(TokenKind.Operator, two, i));
                        i += 2;
                        continue;
                    }
                    if ("+-*/%<>!".IndexOf(c) >= 0) {
                        tokens.Add(new Token(TokenKind.Operator, c.ToString(), i++));
                        continue;
                    }

                    Error($"'{c}' isn't allowed in a formula.", i, 1);
                    return;
                }
                tokens.Add(new Token(TokenKind.End, "end of formula", source.Length));
            }

            private static int Precedence(string op) => op switch {
                "||" => 1,
                "&&" => 2,
                "==" or "!=" => 3,
                "<" or ">" or "<=" or ">=" => 4,
                "+" or "-" => 5,
                "*" or "/" or "%" => 6,
                _ => -1,
            };

            private static OpCode BinaryOp(string op) => op switch {
                "||" => OpCode.Or,
                "&&" => OpCode.And,
                "==" => OpCode.Equal,
                "!=" => OpCode.NotEqual,
                "<" => OpCode.Less,
                ">" => OpCode.Greater,
                "<=" => OpCode.LessEqual,
                ">=" => OpCode.GreaterEqual,
                "+" => OpCode.Add,
                "-" => OpCode.Sub,
                "*" => OpCode.Mul,
                "/" => OpCode.Div,
                _ => OpCode.Mod,
            };

            private void ParseExpression(int minPrecedence)
            {
                ParseUnary();
                while (!failed && Peek.Kind == TokenKind.Operator) {
                    int precedence = Precedence(Peek.Text);
                    if (precedence < 0) {
                        Error($"'{Peek.Text}' can't go here.", Peek.Column, Peek.Text.Length);
                        return;
                    }
                    if (precedence <= minPrecedence)
                        return;
                    var op = Next();
                    ParseExpression(precedence);
                    output.Add(new Instr(BinaryOp(op.Text)));
                }
            }

            private void ParseUnary()
            {
                if (Peek.Kind == TokenKind.Operator && Peek.Text is "-" or "!" or "+") {
                    var op = Next();
                    ParseUnary();
                    if (op.Text == "-")
                        output.Add(new Instr(OpCode.Neg));
                    else if (op.Text == "!")
                        output.Add(new Instr(OpCode.Not));
                    return;
                }
                ParsePrimary();
            }

            private void ParsePrimary()
            {
                var token = Next();
                switch (token.Kind) {
                    case TokenKind.Number:
                        output.Add(Instr.Constant(token.Number));
                        return;
                    case TokenKind.LeftParen:
                        ParseExpression(0);
                        Expect(TokenKind.RightParen, "Missing ')'.");
                        return;
                    case TokenKind.Name:
                        ParseName(token);
                        return;
                    case TokenKind.End:
                        Error("The formula ends too early.", token.Column, 1);
                        return;
                    default:
                        Error($"Unexpected '{token.Text}'.", token.Column, token.Text.Length);
                        return;
                }
            }

            private void ParseName(Token token)
            {
                string name = token.Text;
                if (Peek.Kind == TokenKind.LeftParen) {
                    int function = FindFunction(name);
                    if (function < 0) {
                        Error($"There is no function called '{name}'.", token.Column, name.Length);
                        return;
                    }
                    Next();
                    var (_, arity, op, help) = Functions[function];
                    int count = 0;
                    if (Peek.Kind != TokenKind.RightParen) {
                        while (!failed) {
                            ParseExpression(0);
                            count++;
                            if (Peek.Kind != TokenKind.Comma)
                                break;
                            Next();
                        }
                    }
                    if (failed)
                        return;
                    Expect(TokenKind.RightParen, "Missing ')'.");
                    if (!failed && count != arity)
                        Error($"'{name}' takes {arity} value{(arity == 1 ? "" : "s")}, not {count}. {help}", token.Column, name.Length);
                    output.Add(new Instr(op));
                    return;
                }

                if (Constants.TryGetValue(name.ToLowerInvariant(), out float constant)) {
                    output.Add(Instr.Constant(constant));
                    return;
                }
                if (FindFunction(name) >= 0) {
                    Error($"'{name}' is a function: write {name}(…).", token.Column, name.Length);
                    return;
                }

                int slot = inputs.IndexOf(name);
                if (slot < 0) {
                    if (inputs.Count >= MaxInputs) {
                        Error($"A formula can use at most {MaxInputs} named inputs.", token.Column, name.Length);
                        return;
                    }
                    slot = inputs.Count;
                    inputs.Add(name);
                }
                output.Add(new Instr(OpCode.Slot, slot));
            }

            private void Expect(TokenKind kind, string message)
            {
                if (Peek.Kind != kind) {
                    Error(message, Peek.Column, Peek.Text.Length);
                    return;
                }
                Next();
            }

            private static int FindFunction(string name)
            {
                for (int i = 0; i < Functions.Count; i++) {
                    if (string.Equals(Functions[i].name, name, StringComparison.OrdinalIgnoreCase))
                        return i;
                }
                return -1;
            }
        }
    }
}
