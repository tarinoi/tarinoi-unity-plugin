using System.Collections.Generic;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Tarinoi.Bindings;
using Tarinoi.Expressions;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tarinoi.Tests
{
    /// <summary>
    /// Evaluation (§5.1), line values (§5.6) and entity fields (§5.7). Cases follow
    /// evaluateExpression.spec.js, evaluateInterpolation.spec.js and entityFields.spec.js
    /// in the Tarinoi app, and the worked examples in §5.6.
    /// </summary>
    public class ExpressionTests
    {
        class FakeFunctions
        {
            public readonly List<string> Calls = new List<string>();

            public bool check() { Calls.Add("check"); return true; }
            public double half(object n) => System.Convert.ToDouble(n) / 2;
            public string greeting() => "Well met";
            public string shout(object s) => s + "!";
            public double bump() { Calls.Add("bump"); return 1; }
            public object echo(object v) => v;
        }

        class FakeVariables : ITarinoiVariables
        {
            public readonly Dictionary<string, object> Values = new Dictionary<string, object>();
            public object GetVariable(string name) => Values.TryGetValue(name, out var v) ? v : null;
            public void SetVariable(string name, object value) => Values[name] = value;
        }

        static readonly JObject Template = JObject.Parse(@"{ 'props': [
            { 'name': 'rank', 'data_type': 'number' },
            { 'name': 'title', 'data_type': 'string' },
            { 'name': 'brave', 'data_type': 'boolean' },
            { 'name': 'faction', 'data_type': 'string', 'sub_type': 'list-reference', 'ref_data_type': 'string' },
            { 'name': 'mood', 'data_type': 'string', 'sub_type': 'variable-reference', 'ref_data_type': 'number' },
            { 'name': 'aliases', 'data_type': 'array', 'props': [] },
            { 'name': 'stats', 'data_type': 'dictionary', 'props': [ { 'name': 'score', 'data_type': 'number' } ] }
        ] }");

        FakeFunctions _fn;
        FakeVariables _g;
        FakeVariables _p;
        Dispatcher _d;

        [SetUp]
        public void SetUp()
        {
            var registry = new BindingRegistry();
            _fn = new FakeFunctions();
            _g = new FakeVariables();
            _p = new FakeVariables();
            registry.BindFunctions("g", (object)_fn);
            registry.BindVariables("g", _g);
            registry.BindVariables("p", _p);
            _d = new Dispatcher(registry);

            _g.Values["trust"] = 3L;
            _g.Values["name"] = "Ada";
            _g.Values["met"] = true;
            _p.Values["name"] = "Ada";
            _p.Values["level"] = 7;
            _p.Values["brave"] = true;
            _p.Values["title"] = "";

            _d.SetVariableTypes(new Dictionary<string, string>
            {
                ["g.trust"] = "number", ["g.name"] = "string", ["g.met"] = "boolean",
                ["p.name"] = "string", ["p.level"] = "number", ["p.gold"] = "number", ["p.brave"] = "boolean",
                ["p.title"] = "string", ["p.nickname"] = "string",
            });
            _d.SetFunctionEffects(new Dictionary<string, string>
            {
                ["g.check"] = "pure", ["g.half"] = "pure", ["g.greeting"] = "pure", ["g.shout"] = "pure",
                ["g.bump"] = "mutation", ["g.echo"] = "pure",
            });
            _d.SetLists(new Dictionary<string, List<JObject>>
            {
                ["global/tiers"] = new List<JObject> { JObject.Parse("{'key':'top','option_value':'gold'}") },
                ["global/factions"] = new List<JObject> { JObject.Parse("{'key':'guild','option_value':'The Guild'}") },
            });
            _d.SetEntities(new Dictionary<string, Dispatcher.EntityEntry>
            {
                ["character/npcs/ferryman"] = new Dispatcher.EntityEntry
                {
                    Document = JObject.Parse(@"{ 'identifier': 'ferryman', 'payload': {
                        'label': 'The Ferryman', 'is_player_character': false,
                        'data': { 'rank': 3, 'title': '', 'faction': 'Ls.global.factions.guild',
                                  'stats': [ { 'key': 'strong', 'value': { 'score': 7 } } ] } } }"),
                    Template = Template,
                },
            });
        }

        object Value(string expr) => _d.EvalValue(expr);

        string Line(string text) => _d.RenderLine(text);

        static void ExpectError(string fragment) =>
            LogAssert.Expect(LogType.Error, new Regex(Regex.Escape(fragment)));

        // -- Operators (§5.1) ----------------------------------------------------------------

        [Test]
        public void ArithmeticIsFloatingPointByPrecedence()
        {
            Assert.AreEqual(9d, Value("Var.g.trust + 2 * 3"));
            Assert.AreEqual(3.5d, Value("7 / 2"));
            Assert.AreEqual(-1d, Value("-7 % 3"), "% takes the sign of the dividend");
            Assert.AreEqual(1.5d, Value("7.5 % 2"));
            Assert.AreEqual(-2d, Value("-Var.g.trust - -1"));
            Assert.AreEqual(-4d, Value("(1 - 2) - 3"));
            Assert.AreEqual(2d, Value("1 - (2 - 3)"));
        }

        [Test]
        public void PlusJoinsStringsAndRefusesToMixTypes()
        {
            Assert.AreEqual("Sir Ada", Value("'Sir ' + Var.g.name"));
            ExpectError("same type");
            Assert.IsNull(Value("'Level ' + Var.g.trust"));
            ExpectError("needs a number");
            Assert.IsNull(Value("Var.g.met + 1"));
        }

        [Test]
        public void Comparisons()
        {
            Assert.IsTrue(_d.EvalCondition("Var.g.trust + 2 >= 4"));
            Assert.IsFalse(_d.EvalCondition("Var.g.trust < 3"));
            Assert.IsTrue(_d.EvalCondition("Var.g.trust <= 3 && Var.g.trust > 2.5"));
            Assert.IsTrue(_d.EvalCondition("Var.g.name == 'Ada' && Var.g.name != 'Bob'"));
            Assert.IsTrue(_d.EvalCondition("Var.g.met == (Var.g.trust > 1)"));
            Assert.IsTrue(_d.EvalCondition("Var.g.trust == 3"), "a long variable equals a double literal");
            ExpectError("same type");
            Assert.IsFalse(_d.EvalCondition("Var.g.trust == '3'"), "types never convert");
            ExpectError("needs a number");
            Assert.IsFalse(_d.EvalCondition("Var.g.name < 'B'"));
        }

        [Test]
        public void DivisionAndRemainderByZeroAreErrors()
        {
            ExpectError("division by zero");
            Assert.IsNull(Value("1 / 0"));
            ExpectError("division by zero");
            Assert.IsNull(Value("1 % 0"));
        }

        [Test]
        public void AndOrShortCircuit()
        {
            Assert.IsFalse(_d.EvalCondition("false && Fn.g.check()"));
            Assert.IsTrue(_d.EvalCondition("Var.g.met || Fn.g.check()"));
            CollectionAssert.IsEmpty(_fn.Calls);
            Assert.IsTrue(_d.EvalCondition("Var.g.met && Fn.g.check()"));
            CollectionAssert.AreEqual(new[] { "check" }, _fn.Calls);
        }

        [Test]
        public void Fallbacks()
        {
            Assert.AreEqual("x", Value("'' || 'x'"));
            Assert.AreEqual(0d, Value("0 ?? 1"));
            Assert.AreEqual("x", Value("null ?? 'x'"));
        }

        [Test]
        public void CallsTakeOperatorsInTheirArguments() =>
            Assert.IsTrue(_d.EvalCondition("Fn.g.half(Var.g.trust + 1) == 2"));

        [Test]
        public void AConditionThatIsNotBooleanFailsClosed()
        {
            ExpectError("not true or false");
            Assert.IsFalse(_d.EvalCondition("Var.g.trust + 1"));
        }

        [Test]
        public void OnlyAWholeCallIsASideEffect()
        {
            Assert.IsTrue(_d.IsCallExpression("Fn.g.bump()"));
            Assert.IsTrue(_d.IsCallExpression(" Fn.g.half(Var.g.trust - 1) "));
            Assert.IsFalse(_d.IsCallExpression("Hello {{ Fn.g.greeting() }}"));
            Assert.IsFalse(_d.IsCallExpression("Fn.g.bump() is great"));
            Assert.IsFalse(_d.IsCallExpression("Fn.g.bump() && true"));
        }

        // -- Lines (§5.6) --------------------------------------------------------------------

        [Test]
        public void LineReplacesReferencesWithValues()
        {
            Assert.AreEqual("Hello, Ada.", Line("Hello, {{ Var.p.name }}."));
            Assert.AreEqual("Tier: gold", Line("Tier: {{Ls.global.tiers.top}}"));
        }

        [Test]
        public void LineRendersNumbersBooleansAndUnset()
        {
            Assert.AreEqual("7/0/true", Line("{{ Var.p.level }}/{{ Var.p.gold }}/{{ Var.p.brave }}"));
            Assert.AreEqual("[]", Line("[{{ Var.p.nickname }}]"));
            Assert.AreEqual("3.5 0.30000000000000004 0.3333333333333333", Line("{{ 7 / 2 }} {{ 0.1 + 0.2 }} {{ 1 / 3 }}"));
        }

        [Test]
        public void LineFallbacks()
        {
            Assert.AreEqual("stranger", Line("{{ Var.p.title || 'stranger' }}"));
            Assert.AreEqual("", Line("{{ Var.p.title ?? 'stranger' }}"));
            Assert.AreEqual("none", Line("{{ Var.p.gold || 'none' }}"));
            Assert.AreEqual("0", Line("{{ Var.p.gold ?? 'none' }}"));
            Assert.AreEqual("Ada", Line("{{ Var.nope.x || Var.p.name }}"));
            Assert.AreEqual("friend", Line("{{ Fn.g.unknown() ?? 'friend' }}"));
        }

        [Test]
        public void LineCallsPureFunctionsOnly()
        {
            Assert.AreEqual("Well met, hey!", Line("{{ Fn.g.greeting() }}, {{ Fn.g.shout('hey') }}"));
            Assert.AreEqual("refused", Line("{{ Fn.g.bump() ?? 'refused' }}"));
            ExpectError("not declared pure");
            Assert.AreEqual("[]", Line("[{{ Fn.g.bump() }}]"));
            CollectionAssert.IsEmpty(_fn.Calls, "never called for display");
        }

        [Test]
        public void LineUnresolvedRendersEmptyAndIsReportedOnce()
        {
            ExpectError("did not resolve");
            Assert.AreEqual("ab", Line("a{{ Fn.g.unknown() }}b"));
            Assert.AreEqual("ab", Line("a{{ Fn.g.unknown() }}b"));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void WorkedExamplesFromTheSpec()
        {
            _p.Values.Clear();
            _p.Values["name"] = "Ada";
            Assert.AreEqual("Hi Ada!", Line("Hi {{ Var.p.name }}!"));
            Assert.AreEqual("0 gold", Line("{{ Var.p.gold }} gold"));
            Assert.AreEqual("no gold", Line("{{ Var.p.gold || 'no' }} gold"));
            Assert.AreEqual("0 gold", Line("{{ Var.p.gold ?? 'no' }} gold"));
            Assert.AreEqual("a stranger", Line("{{ Fn.x.f() ?? 'a stranger' }}"));
            ExpectError("did not resolve");
            Assert.AreEqual(".", Line("{{ Fn.x.f() }}."));
            Assert.AreEqual("{{ not a value }}", Line("\\{{ not a value }}"));
            ExpectError("shown as written");
            Assert.AreEqual("{{ Var.p. }}", Line("{{ Var.p. }}"));
        }

        [Test]
        public void LineOperatorsAndEscapes()
        {
            Assert.AreEqual("14 gold, Sir Ada", Line("{{ Var.p.level * 2 }} gold, {{ 'Sir ' + Var.p.name }}"));
            Assert.AreEqual("{{ not this }} but Ada", Line("\\{{ not this }} but {{ Var.p.name }}"));
        }

        [Test]
        public void FormatNumber()
        {
            Assert.AreEqual("7", Dispatcher.FormatNumber(7));
            Assert.AreEqual("-2.5", Dispatcher.FormatNumber(-2.5));
            Assert.AreEqual("0", Dispatcher.FormatNumber(-0.0));
            Assert.AreEqual("1234567", Dispatcher.FormatNumber(1234567));
            Assert.AreEqual("0.30000000000000004", Dispatcher.FormatNumber(0.1 + 0.2));
            Assert.AreEqual("10", Dispatcher.FormatNumber(10));
            Assert.AreEqual("100", Dispatcher.FormatNumber(100));
            Assert.AreEqual("0.001", Dispatcher.FormatNumber(0.001));
            Assert.AreEqual("-10", Dispatcher.FormatNumber(-10));
        }

        // -- Entities and entity fields (§5.7) -----------------------------------------------

        [Test]
        public void LineShowsAnEntityAsItsLabel() =>
            Assert.AreEqual("The Ferryman", Line("{{ Ent.character.npcs.ferryman }}"));

        [Test]
        public void EntityFieldsReadTheStoredDocument()
        {
            Assert.AreEqual(3d, Value("Ent.character.npcs.ferryman.payload.data.rank"));
            Assert.AreEqual("The Ferryman", Value("Ent.character.npcs.ferryman.payload.label"));
            Assert.AreEqual("ferryman", Value("Ent.character.npcs.ferryman.identifier"));
            Assert.AreEqual(false, Value("Ent.character.npcs.ferryman.payload.is_player_character"));
            Assert.AreEqual(7d, Value("Ent.character.npcs.ferryman.payload.data.stats.strong.score"));
            Assert.AreEqual("The Guild", Value("Ent.character.npcs.ferryman.payload.data.faction"));
        }

        [TestCase("payload.data.aliases")]
        [TestCase("payload.data.stats")]
        [TestCase("payload.data.stats.weak.score")]
        [TestCase("payload.data.mood")]
        [TestCase("payload.data.rank.x")]
        [TestCase("payload.data.nope")]
        [TestCase("payload.avatar_refs")]
        [TestCase("payload.data.brave")]
        public void UnreachableFieldsAreUnresolved(string path) =>
            Assert.AreEqual("none", Line($"{{{{ Ent.character.npcs.ferryman.{path} ?? 'none' }}}}"));

        [Test]
        public void EntityFieldsInConditionsAndArguments()
        {
            Assert.IsTrue(_d.EvalCondition("Ent.character.npcs.ferryman.payload.data.rank + 2 >= 5"));
            Assert.AreEqual(3d, _d.EvalCall("Fn.g.echo(Ent.character.npcs.ferryman.payload.data.rank)"),
                "a function receives the field's value, not the reference");
            Assert.AreEqual("The Ferryman",
                (string)((JObject)_d.EvalCall("Fn.g.echo(Ent.character.npcs.ferryman)"))["label"]);
        }

        [Test]
        public void EntityFieldTypeTable()
        {
            EntityFields.FieldType T(string p) => EntityFields.Type(Template, p.Split('.'));
            Assert.AreEqual("number", T("payload.data.rank").DataType);
            Assert.IsTrue(T("payload.data.faction").ListRef);
            Assert.AreEqual("number", T("payload.data.stats.anything.score").DataType);
            Assert.AreEqual("unknown field", T("payload.data.stats.strong.nope").Issue);
            Assert.AreEqual("unsupported field", T("payload.data.aliases").Issue);
            Assert.AreEqual("unsupported field", T("payload.data.stats.strong").Issue);
            Assert.AreEqual("unknown field", T("payload.data").Issue);
        }

        // -- Cards ---------------------------------------------------------------------------

        [Test]
        public void CardArguments()
        {
            var card = new JObject { ["base_ref"] = "line" };
            _d.SetContextCard(card, "abc-123");
            Assert.AreSame(card, _d.EvalCall("Fn.g.echo(Card.CurrentContextCard)"));
            Assert.AreEqual("DwlD3-K_OeTgSg7UZ8X4I", _d.EvalCall("Fn.g.echo(Card.DwlD3-K_OeTgSg7UZ8X4I)"));
            Assert.AreEqual("abc-123", _d.ContextCardId);
            ExpectError("not a value to show");
            Assert.AreEqual("[]", Line("[{{ Card.CurrentContextCard }}]"));
        }
    }
}
