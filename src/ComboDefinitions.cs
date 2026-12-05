using System.Collections.Generic;
using System.Linq;

namespace EtabsTools
{
    /// <summary>Load roles used in the combination table (mapped to ETABS load cases in the form).</summary>
    public enum Role { D, L, Wx, Wy, RespX, RespY, E, TPos, TNeg }

    public enum ComboGroup { Ultimate, Working, UltimateSpecial, WorkingSpecial }

    /// <summary>One term of a combination: Factor x Role (x alpha when TimesAlpha).</summary>
    public class Term
    {
        public Role Role;
        public double Factor;
        public bool TimesAlpha;
        public Term(Role role, double factor, bool timesAlpha = false)
        { Role = role; Factor = factor; TimesAlpha = timesAlpha; }
    }

    public class ComboDef
    {
        public ComboGroup Group;
        public string Number;            // number as written in the company sheet (keeps traceability)
        public Term[] Terms;
        public bool NeedsWind, NeedsSeismic, NeedsEarth, NeedsTemp;
        /// <summary>True for the "-RESP" mirror combos. ETABS response spectrum results are already
        /// +/- (enveloped), so these give the exact same results as their positive twin.</summary>
        public bool IsRsMirror;

        public string Name
        {
            get
            {
                switch (Group)
                {
                    case ComboGroup.Ultimate: return "ULT" + Number.PadLeft(2, '0');
                    case ComboGroup.Working: return "WRK" + Number.PadLeft(2, '0');
                    case ComboGroup.UltimateSpecial: return "ULT-S" + Number;
                    default: return "WRK-S" + Number;
                }
            }
        }

        public bool IsUltimate => Group == ComboGroup.Ultimate || Group == ComboGroup.UltimateSpecial;

        public string Formula
        {
            get
            {
                var parts = new List<string>();
                foreach (var t in Terms)
                {
                    string sign = t.Factor < 0 ? "- " : (parts.Count == 0 ? "" : "+ ");
                    double f = System.Math.Abs(t.Factor);
                    string fs = f == 1.0 ? "" : f.ToString("0.###") + " ";
                    string a = t.TimesAlpha ? "α" : "";
                    parts.Add(sign + fs + a + RoleText(t.Role));
                }
                return string.Join(" ", parts);
            }
        }

        public static string RoleText(Role r)
        {
            switch (r)
            {
                case Role.RespX: return "RESPX";
                case Role.RespY: return "RESPY";
                case Role.TPos: return "T(+)";
                case Role.TNeg: return "T(-)";
                default: return r.ToString();
            }
        }
    }

    /// <summary>The company combination sheet ("ALL Load Combinations"), written as data.</summary>
    public static class ComboTable
    {
        static Term T(Role r, double f, bool a = false) => new Term(r, f, a);

        static ComboDef C(ComboGroup g, string n, params Term[] terms)
        {
            var c = new ComboDef { Group = g, Number = n, Terms = terms };
            c.NeedsWind = terms.Any(t => t.Role == Role.Wx || t.Role == Role.Wy);
            c.NeedsSeismic = terms.Any(t => t.Role == Role.RespX || t.Role == Role.RespY);
            c.NeedsEarth = terms.Any(t => t.Role == Role.E);
            c.NeedsTemp = terms.Any(t => t.Role == Role.TPos || t.Role == Role.TNeg);
            c.IsRsMirror = terms.Any(t => (t.Role == Role.RespX || t.Role == Role.RespY) && t.Factor < 0);
            return c;
        }

        public static List<ComboDef> All()
        {
            const ComboGroup U = ComboGroup.Ultimate, W = ComboGroup.Working,
                             US = ComboGroup.UltimateSpecial, WS = ComboGroup.WorkingSpecial;
            const Role D = Role.D, L = Role.L, WX = Role.Wx, WY = Role.Wy, RX = Role.RespX, RY = Role.RespY,
                       E = Role.E, TP = Role.TPos, TN = Role.TNeg;

            return new List<ComboDef>
            {
                // ---------------- ULTIMATE ----------------
                C(U, "1",  T(D,1.4),  T(L,1.6)),
                C(U, "2",  T(D,1.12), T(L,1.28), T(WX, 1.28)),
                C(U, "3",  T(D,1.12), T(L,1.28), T(WX,-1.28)),
                C(U, "4",  T(D,1.12), T(L,1.28), T(WY, 1.28)),
                C(U, "5",  T(D,1.12), T(L,1.28), T(WY,-1.28)),
                C(U, "6",  T(D,1.12), T(L,1,true), T(RX, 1.0), T(RY, 0.3)),
                C(U, "7",  T(D,1.12), T(L,1,true), T(RX,-1.0), T(RY,-0.3)),
                C(U, "8",  T(D,1.12), T(L,1,true), T(RX, 0.3), T(RY, 1.0)),
                C(U, "9",  T(D,1.12), T(L,1,true), T(RX,-0.3), T(RY,-1.0)),
                C(U, "10", T(D,1.4),  T(L,1.6), T(E,1.6)),
                C(U, "11", T(D,1.4),  T(TP,1.4)),
                C(U, "12", T(D,1.12), T(L,1.28), T(TP,1.12)),
                C(U, "13", T(D,1.4),  T(TN,1.4)),
                C(U, "14", T(D,1.12), T(L,1.28), T(TN,1.12)),
                C(U, "15", T(D,0.9)),
                C(U, "16", T(D,0.9), T(WX, 1.3)),
                C(U, "17", T(D,0.9), T(WX,-1.3)),
                C(U, "18", T(D,0.9), T(WY, 1.3)),
                C(U, "19", T(D,0.9), T(WY,-1.3)),
                C(U, "20", T(D,0.9), T(RX,1.0), T(RY,0.3)),
                C(U, "21", T(D,0.9), T(RX,0.3), T(RY,1.0)),
                C(U, "22", T(D,0.9), T(E,1.6)),

                // ---------------- WORKING ----------------
                C(W, "1",  T(D,1), T(L,1)),
                C(W, "2",  T(D,1), T(L,1), T(WX, 1)),
                C(W, "3",  T(D,1), T(L,1), T(WX,-1)),
                C(W, "4",  T(D,1), T(L,1), T(WY, 1)),
                C(W, "5",  T(D,1), T(L,1), T(WY,-1)),
                C(W, "6",  T(D,1), T(L,0.83,true), T(RX, 0.714), T(RY, 0.214)),
                C(W, "7",  T(D,1), T(L,0.83,true), T(RX,-0.714), T(RY,-0.214)),
                C(W, "8",  T(D,1), T(L,0.83,true), T(RX, 0.214), T(RY, 0.714)),
                C(W, "9",  T(D,1), T(L,0.83,true), T(RX,-0.214), T(RY,-0.714)),
                C(W, "10", T(D,1), T(L,1), T(E,1)),
                C(W, "11", T(D,0.9)),
                C(W, "12", T(D,0.9), T(WX, 1)),
                C(W, "13", T(D,0.9), T(WX,-1)),
                C(W, "14", T(D,0.9), T(WY, 1)),
                C(W, "15", T(D,0.9), T(WY,-1)),
                C(W, "16", T(D,0.9), T(RX, 0.714), T(RY, 0.214)),
                C(W, "17", T(D,0.9), T(RX,-0.714), T(RY,-0.214)),
                C(W, "18", T(D,0.9), T(RX, 0.214), T(RY, 0.714)),
                C(W, "19", T(D,0.9), T(RX,-0.214), T(RY,-0.714)),
                C(W, "20", T(D,0.9), T(E,1)),

                // ---------------- SPECIAL (seismic + earth/water pressure) ----------------
                C(US, "1", T(D,1.12), T(L,1,true), T(RX,1.0), T(RY,0.3), T(E,1.12)),
                C(US, "2", T(D,1.12), T(L,1,true), T(RX,0.3), T(RY,1.0), T(E,1.12)),
                C(US, "3", T(D,0.9), T(RX,1.0), T(RY,0.3), T(E,1.6)),
                C(US, "4", T(D,0.9), T(RX,0.3), T(RY,1.0), T(E,1.6)),

                C(WS, "1", T(D,1), T(L,0.83,true), T(RX, 0.714), T(RY, 0.214), T(E,1)),
                C(WS, "2", T(D,1), T(L,0.83,true), T(RX,-0.714), T(RY,-0.214), T(E,1)),
                C(WS, "3", T(D,1), T(L,0.83,true), T(RX, 0.214), T(RY, 0.714), T(E,1)),
                C(WS, "4", T(D,1), T(L,0.83,true), T(RX,-0.214), T(RY,-0.714), T(E,1)),
                C(WS, "5", T(D,0.9), T(RX, 0.714), T(RY, 0.214), T(E,1)),
                C(WS, "6", T(D,0.9), T(RX,-0.714), T(RY,-0.214), T(E,1)),
                C(WS, "7", T(D,0.9), T(RX, 0.214), T(RY, 0.714), T(E,1)),
                C(WS, "8", T(D,0.9), T(RX,-0.214), T(RY,-0.714), T(E,1)),
            };
        }
    }

    public class ComboOptions
    {
        public bool Wind = true, Seismic = true, Earth, Temp, Special = true, SkipRsMirrors = true;
        public bool Ultimate = true, Working = true;
        public double Alpha = 0.5;
    }

    public static class ComboFilter
    {
        public static List<ComboDef> Select(ComboOptions o)
        {
            return ComboTable.All().Where(c =>
                (c.IsUltimate ? o.Ultimate : o.Working) &&
                (!c.NeedsWind || o.Wind) &&
                (!c.NeedsSeismic || o.Seismic) &&
                (!c.NeedsEarth || o.Earth) &&
                (!c.NeedsTemp || o.Temp) &&
                (!(c.Group == ComboGroup.UltimateSpecial || c.Group == ComboGroup.WorkingSpecial) || o.Special) &&
                (!c.IsRsMirror || !o.SkipRsMirrors)
            ).ToList();
        }
    }
}
