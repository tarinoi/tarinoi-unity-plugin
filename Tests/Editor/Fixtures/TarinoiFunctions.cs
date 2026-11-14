using Tarinoi;
using Tarinoi.Bindings;

namespace Tarinoi.Tests.Fixtures
{
    /// <summary>
    /// What <c>CodeEmitter.Functions</c> emits for the <c>tarinoi</c> collection, in the
    /// fixture namespace: the base the golden scaffold derives from, so the scaffold
    /// compiles into the test assembly and its behaviour can be tested for real.
    /// </summary>
    public abstract partial class TarinoiFunctions : ITarinoiFunctions
    {
        public virtual double Abs(object n) { Unimplemented("Abs"); return 0d; }
        public virtual double CardVisitCount(object card) { Unimplemented("CardVisitCount"); return 0d; }
        public virtual bool CardVisited(object card) { Unimplemented("CardVisited"); return false; }
        public virtual double Ceiling(object n) { Unimplemented("Ceiling"); return 0d; }
        public virtual bool Chance(object probability) { Unimplemented("Chance"); return false; }
        public virtual double Clamp(object n, object min, object max) { Unimplemented("Clamp"); return 0d; }
        public virtual void ClearFlag(object flagRef) => Unimplemented("ClearFlag");
        public virtual bool FlagIsSet(object flagRef) { Unimplemented("FlagIsSet"); return false; }
        public virtual double Floor(object n) { Unimplemented("Floor"); return 0d; }
        public virtual void IncrementCounter(object counterRef, object delta) => Unimplemented("IncrementCounter");
        public virtual double Max(object a, object b) { Unimplemented("Max"); return 0d; }
        public virtual double Min(object a, object b) { Unimplemented("Min"); return 0d; }
        public virtual bool NumberAtLeast(object a, object b) { Unimplemented("NumberAtLeast"); return false; }
        public virtual bool NumberAtMost(object a, object b) { Unimplemented("NumberAtMost"); return false; }
        public virtual bool NumberEquals(object a, object b) { Unimplemented("NumberEquals"); return false; }
        public virtual bool NumberGreaterThan(object a, object b) { Unimplemented("NumberGreaterThan"); return false; }
        public virtual bool NumberLessThan(object a, object b) { Unimplemented("NumberLessThan"); return false; }
        public virtual string NumberToString(object n) { Unimplemented("NumberToString"); return ""; }
        public virtual double Random() { Unimplemented("Random"); return 0d; }
        public virtual double RandomInteger(object min, object max) { Unimplemented("RandomInteger"); return 0d; }
        public virtual double Round(object n) { Unimplemented("Round"); return 0d; }
        public virtual double RoundToPlaces(object n, object places) { Unimplemented("RoundToPlaces"); return 0d; }
        public virtual void SetCounter(object counterRef, object value) => Unimplemented("SetCounter");
        public virtual void SetFlag(object flagRef) => Unimplemented("SetFlag");
        public virtual void SetFlagTo(object flagRef, object value) => Unimplemented("SetFlagTo");
        public virtual void SetText(object textRef, object value) => Unimplemented("SetText");
        public virtual bool StringEquals(object a, object b) { Unimplemented("StringEquals"); return false; }
        public virtual double StringToNumber(object s) { Unimplemented("StringToNumber"); return 0d; }
        public virtual void ToggleFlag(object flagRef) => Unimplemented("ToggleFlag");
        public virtual double Truncate(object n) { Unimplemented("Truncate"); return 0d; }

        static void Unimplemented(string name) =>
            TarinoiLog.Error($"TarinoiFunctions.{name} is not implemented. Override it in your bindings class.");

        public bool HasFunction(string name)
        {
            switch (name)
            {
                case "Abs": case "CardVisitCount": case "CardVisited": case "Ceiling":
                case "Chance": case "Clamp": case "ClearFlag": case "FlagIsSet":
                case "Floor": case "IncrementCounter": case "Max": case "Min":
                case "NumberAtLeast": case "NumberAtMost": case "NumberEquals": case "NumberGreaterThan":
                case "NumberLessThan": case "NumberToString": case "Random": case "RandomInteger":
                case "Round": case "RoundToPlaces": case "SetCounter": case "SetFlag":
                case "SetFlagTo": case "SetText": case "StringEquals": case "StringToNumber":
                case "ToggleFlag": case "Truncate":
                    return true;
                default:
                    return false;
            }
        }

        public bool TryInvoke(string name, object[] args, out object result)
        {
            result = null;
            switch (name)
            {
                case "Abs": result = Abs(args[0]); return true;
                case "CardVisitCount": result = CardVisitCount(args[0]); return true;
                case "CardVisited": result = CardVisited(args[0]); return true;
                case "Ceiling": result = Ceiling(args[0]); return true;
                case "Chance": result = Chance(args[0]); return true;
                case "Clamp": result = Clamp(args[0], args[1], args[2]); return true;
                case "ClearFlag": ClearFlag(args[0]); return true;
                case "FlagIsSet": result = FlagIsSet(args[0]); return true;
                case "Floor": result = Floor(args[0]); return true;
                case "IncrementCounter": IncrementCounter(args[0], args[1]); return true;
                case "Max": result = Max(args[0], args[1]); return true;
                case "Min": result = Min(args[0], args[1]); return true;
                case "NumberAtLeast": result = NumberAtLeast(args[0], args[1]); return true;
                case "NumberAtMost": result = NumberAtMost(args[0], args[1]); return true;
                case "NumberEquals": result = NumberEquals(args[0], args[1]); return true;
                case "NumberGreaterThan": result = NumberGreaterThan(args[0], args[1]); return true;
                case "NumberLessThan": result = NumberLessThan(args[0], args[1]); return true;
                case "NumberToString": result = NumberToString(args[0]); return true;
                case "Random": result = Random(); return true;
                case "RandomInteger": result = RandomInteger(args[0], args[1]); return true;
                case "Round": result = Round(args[0]); return true;
                case "RoundToPlaces": result = RoundToPlaces(args[0], args[1]); return true;
                case "SetCounter": SetCounter(args[0], args[1]); return true;
                case "SetFlag": SetFlag(args[0]); return true;
                case "SetFlagTo": SetFlagTo(args[0], args[1]); return true;
                case "SetText": SetText(args[0], args[1]); return true;
                case "StringEquals": result = StringEquals(args[0], args[1]); return true;
                case "StringToNumber": result = StringToNumber(args[0]); return true;
                case "ToggleFlag": ToggleFlag(args[0]); return true;
                case "Truncate": result = Truncate(args[0]); return true;
                default: return false;
            }
        }
    }

    /// <summary>A generated variables class, as far as default binding is concerned.</summary>
    public partial class GlobalVariables : ITarinoiVariables
    {
        public const string Collection = "global";

        public bool Met;

        public object GetVariable(string name) => name == "met" ? Met : (object)null;
        public void SetVariable(string name, object value) { if (name == "met") Met = ValueConvert.ToBool(value); }
    }
}
