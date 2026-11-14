using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Tarinoi.Expressions;

namespace Tarinoi.Tests
{
    /// <summary>
    /// The expression grammar ("Writing your own integration" §5.1) and the line
    /// segmentation of §5.6. Trees are compared through <see cref="ExprNode.ToString"/>,
    /// which parenthesises every binary operator, so precedence shows in the text.
    /// </summary>
    public class ExpressionParserTests
    {
        static ExprNode Ast(string expr)
        {
            var parsed = ExpressionParser.Parse(expr);
            Assert.IsTrue(parsed.Ok, $"'{expr}' should parse: {parsed.Error}");
            return parsed.Ast;
        }

        static string Tree(string expr) => Ast(expr).ToString();

        static string Error(string expr)
        {
            var parsed = ExpressionParser.Parse(expr);
            Assert.IsFalse(parsed.Ok, $"'{expr}' should not parse");
            return parsed.Error;
        }

        // -- Literals ------------------------------------------------------------------------

        [Test]
        public void EmptyIsAnError()
        {
            Assert.AreEqual("empty expression", Error(""));
            Assert.AreEqual("empty expression", Error("   "));
        }

        [Test]
        public void Keywords()
        {
            Assert.AreEqual(true, ((Literal)Ast("true")).Value);
            Assert.AreEqual(false, ((Literal)Ast("false")).Value);
            Assert.IsNull(((Literal)Ast("null")).Value);
        }

        [Test]
        public void NumbersAreDoubles()
        {
            Assert.AreEqual(3d, ((Literal)Ast("3")).Value);
            Assert.AreEqual(1.5d, ((Literal)Ast("1.5")).Value);
        }

        [Test]
        public void MinusBeforeANumberIsPartOfIt()
        {
            Assert.AreEqual(-1d, ((Literal)Ast("-1")).Value);
            Assert.IsInstanceOf<UnaryNode>(Ast("- 1"), "with a space it is a negation");
        }

        [Test]
        public void StringsInEitherQuoteWithEscapes()
        {
            Assert.AreEqual("hello", ((Literal)Ast("\"hello\"")).Value);
            Assert.AreEqual("hello", ((Literal)Ast("'hello'")).Value);
            Assert.AreEqual("it's", ((Literal)Ast("'it\\'s'")).Value);
            Assert.AreEqual("a\nb", ((Literal)Ast("\"a\\nb\"")).Value);
            Assert.AreEqual("a || b, c", ((Literal)Ast("'a || b, c'")).Value);
        }

        [Test]
        public void UnterminatedStringIsAnError() => Assert.AreEqual("unterminated string", Error("'abc"));

        // -- References and calls ------------------------------------------------------------

        [Test]
        public void ReferencesOfAnyLength()
        {
            var r = (RefNode)Ast("Ent.character.npcs.ferryman.payload.data.stats.strong.score");
            Assert.AreEqual("Ent", r.Prefix);
            Assert.AreEqual(9, r.Segments.Count);
            Assert.AreEqual("Ls.global.tiers.top", Tree("Ls.global.tiers.top"));
        }

        [Test]
        public void CardReferenceKeepsDashesInTheId()
        {
            var r = (RefNode)Ast("Card.DwlD3-K_OeTgSg7UZ8X4I");
            CollectionAssert.AreEqual(new[] { "Card", "DwlD3-K_OeTgSg7UZ8X4I" }, r.Segments);
        }

        [Test]
        public void IncompleteReferencesAreErrors()
        {
            StringAssert.Contains("incomplete reference", Error("Var.p."));
            StringAssert.Contains("incomplete reference", Error("Ent.boss.$name.x"));
        }

        [Test]
        public void CallArgumentsAreExpressions()
        {
            var call = (CallNode)Ast("Fn.a.f(Var.c.d + 1, 'x', Fn.a.g(true))");
            Assert.AreEqual("a", call.Collection);
            Assert.AreEqual("f", call.Name);
            Assert.AreEqual(3, call.Args.Count);
            Assert.AreEqual("(Var.c.d + 1)", call.Args[0].ToString());
            Assert.IsInstanceOf<CallNode>(call.Args[2]);
        }

        [Test]
        public void OnlyFnReferencesCanBeCalled() => StringAssert.Contains("not a function", Error("Var.a.b()"));

        [Test]
        public void UnclosedCallIsAnError()
        {
            StringAssert.Contains("unclosed call", Error("Fn.a.f(1"));
            StringAssert.Contains("unexpected", Error("Fn.a.f(1 2)"));
        }

        [Test]
        public void IsCall()
        {
            Assert.IsTrue(ExpressionParser.IsCall(Ast("Fn.a.f(1)")));
            Assert.IsFalse(ExpressionParser.IsCall(Ast("Fn.a.f(1) && true")));
            Assert.IsFalse(ExpressionParser.IsCall(Ast("Var.a.b")));
        }

        // -- Operators and precedence --------------------------------------------------------

        [Test]
        public void Precedence()
        {
            Assert.AreEqual("(1 + (2 * 3))", Tree("1 + 2 * 3"));
            Assert.AreEqual("((1 - 2) - 3)", Tree("1 - 2 - 3"));
            Assert.AreEqual("((a.b ?? c.d) || e.f)", Tree("a.b ?? c.d || e.f"));
            Assert.AreEqual("(true || (false && true))", Tree("true || false && true"));
            Assert.AreEqual("((((Var.g.t + 2) >= 4) == true) && x.y)", Tree("Var.g.t + 2 >= 4 == true && x.y"));
        }

        [Test]
        public void TwoCharacterOperatorsAreReadWhole()
        {
            Assert.AreEqual("<=", ((BinaryNode)Ast("1 <= 2")).Op);
            Assert.AreEqual("!=", ((BinaryNode)Ast("1 != 2")).Op);
        }

        [Test]
        public void UnaryBindsTighterThanAnyBinaryOperator()
        {
            Assert.AreEqual("(!a.b && c.d)", Tree("!a.b && c.d"));
            Assert.AreEqual("(-Var.g.t - -1)", Tree("-Var.g.t - -1"));
            Assert.AreEqual("!!true", Tree("!!true"));
        }

        [Test]
        public void ParenthesesGroup()
        {
            Assert.AreEqual("((true || false) && true)", Tree("(true || false) && true"));
            Assert.AreEqual("(a.b && !(c.d || e.f))", Tree("a.b && !(c.d || e.f)"));
        }

        [Test]
        public void SpacingDoesNotMatter() =>
            Assert.AreEqual(Tree(" Fn.a.f( 1 , 2 )  &&  ! x.y "), Tree("Fn.a.f(1,2)&&!x.y"));

        [Test]
        public void SyntaxErrors()
        {
            StringAssert.Contains("unexpected", Error("true true"));
            StringAssert.Contains("unclosed '('", Error("(true"));
            StringAssert.Contains("expected a value", Error("1 +"));
            StringAssert.Contains("unexpected character", Error("a.b # c"));
        }

        // -- Lines (§5.6) --------------------------------------------------------------------

        static List<LineSegment> Line(string text) => ExpressionParser.ParseLine(text).ToList();

        [Test]
        public void ALineWithoutBracesIsOneTextSegment()
        {
            var segs = Line("Hello.");
            Assert.AreEqual(1, segs.Count);
            Assert.IsFalse(segs[0].IsValue);
            Assert.IsFalse(ExpressionParser.HasInterpolation("Hello."));
        }

        [Test]
        public void ALineSplitsIntoTextAndValues()
        {
            var segs = Line("Hi {{ Var.p.name }}!");
            Assert.AreEqual(3, segs.Count);
            Assert.AreEqual("Hi ", segs[0].Text);
            Assert.AreEqual("{{ Var.p.name }}", segs[1].Text);
            Assert.AreEqual("Var.p.name", segs[1].Expression.ToString());
            Assert.AreEqual("!", segs[2].Text);
        }

        [Test]
        public void EscapedBracesAreText()
        {
            var segs = Line("\\{{ not a value }}");
            Assert.AreEqual(1, segs.Count);
            Assert.AreEqual("{{ not a value }}", segs[0].Text);
            Assert.IsFalse(ExpressionParser.HasInterpolation("\\{{ x }}"));
        }

        [Test]
        public void TheFirstClosingBracesCloseEvenInsideAString()
        {
            var segs = Line("{{ 'a}}b' }}");
            Assert.AreEqual("{{ 'a}}", segs[0].Text);
            Assert.AreEqual("unterminated string", segs[0].Error);
        }

        [Test]
        public void AnUnclosedInterpolationIsAnError()
        {
            var segs = Line("a {{ Var.p.x and {{ Var.p.y }}");
            Assert.AreEqual("{{ Var.p.x and ", segs[1].Text);
            Assert.AreEqual("unclosed {{", segs[1].Error);
            Assert.AreEqual("Var.p.y", segs[2].Expression.ToString(), "the later one still parses");
        }
    }
}
