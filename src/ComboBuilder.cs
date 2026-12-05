using System;
using System.Collections.Generic;
using System.Linq;
using ETABSv1;

namespace EtabsTools
{
    public class ComboResult
    {
        public string Name, Formula, Status;
        public bool Ok;
    }

    /// <summary>What the form needs from ETABS (lets the form run without ETABS for previews/tests).</summary>
    public interface IComboTarget
    {
        string[] GetLoadCases();
        List<ComboResult> Create(List<ComboDef> combos, Dictionary<Role, List<string>> map, double alpha, bool replaceExisting, bool envUlt, bool envWrk);
    }

    /// <summary>Creates the selected combinations in the open ETABS model through the API.</summary>
    public class ComboBuilder : IComboTarget
    {
        public const string EnvUlt = "ENV-ULT";
        public const string EnvWrk = "ENV-WRK";

        readonly cSapModel _model;
        public ComboBuilder(cSapModel model) { _model = model; }

        public string[] GetLoadCases()
        {
            int n = 0; string[] names = null;
            _model.LoadCases.GetNameList(ref n, ref names);
            return names ?? new string[0];
        }

        public HashSet<string> GetCombos()
        {
            int n = 0; string[] names = null;
            _model.RespCombo.GetNameList(ref n, ref names);
            return new HashSet<string>(names ?? new string[0], StringComparer.OrdinalIgnoreCase);
        }

        /// <param name="map">Role -> ETABS load case names (D and L can hold several cases).</param>
        public List<ComboResult> Create(List<ComboDef> combos, Dictionary<Role, List<string>> map,
                                        double alpha, bool replaceExisting, bool envUlt = true, bool envWrk = true)
        {
            var results = new List<ComboResult>();
            var existing = GetCombos();

            // Envelopes reference the other combos, so they are removed first and rebuilt last.
            // Only envelopes that will be rebuilt are removed (a user-kept envelope may reference these combos).
            if (envUlt && existing.Contains(EnvUlt) && replaceExisting) _model.RespCombo.Delete(EnvUlt);
            if (envWrk && existing.Contains(EnvWrk) && replaceExisting) _model.RespCombo.Delete(EnvWrk);

            var createdUlt = new List<string>();
            var createdWrk = new List<string>();

            foreach (var c in combos)
            {
                var r = new ComboResult { Name = c.Name, Formula = c.Formula };
                results.Add(r);
                try
                {
                    if (existing.Contains(c.Name))
                    {
                        if (!replaceExisting) { r.Status = "Skipped: name already exists"; continue; }
                        if (_model.RespCombo.Delete(c.Name) != 0)
                        { r.Status = "Error: could not delete existing combo (used elsewhere?)"; continue; }
                    }

                    if (_model.RespCombo.Add(c.Name, 0) != 0)   // 0 = Linear Additive
                    { r.Status = "Error: ETABS refused to add the combo"; continue; }

                    string err = AddTerms(c, map, alpha);
                    if (err != null) { _model.RespCombo.Delete(c.Name); r.Status = "Error: " + err; continue; }

                    r.Ok = true; r.Status = "Created";
                    (c.IsUltimate ? createdUlt : createdWrk).Add(c.Name);
                }
                catch (Exception ex) { r.Status = "Error: " + ex.Message; }
            }

            if (envUlt && createdUlt.Count > 0) results.Add(MakeEnvelope(EnvUlt, createdUlt, replaceExisting));
            if (envWrk && createdWrk.Count > 0) results.Add(MakeEnvelope(EnvWrk, createdWrk, replaceExisting));
            return results;
        }

        string AddTerms(ComboDef c, Dictionary<Role, List<string>> map, double alpha)
        {
            // Merge factors per load case (in case one case is mapped to two roles).
            var factors = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();
            foreach (var t in c.Terms)
            {
                List<string> cases;
                if (!map.TryGetValue(t.Role, out cases) || cases == null || cases.Count == 0)
                    return "no load case selected for " + ComboDef.RoleText(t.Role);
                double f = t.Factor * (t.TimesAlpha ? alpha : 1.0);
                foreach (var lc in cases)
                {
                    if (!factors.ContainsKey(lc)) { factors[lc] = 0; order.Add(lc); }
                    factors[lc] += f;
                }
            }
            foreach (var lc in order)
            {
                eCNameType type = eCNameType.LoadCase;
                double sf = Math.Round(factors[lc], 6);
                if (_model.RespCombo.SetCaseList(c.Name, ref type, lc, sf) != 0)
                    return "could not add load case '" + lc + "'";
            }
            return null;
        }

        ComboResult MakeEnvelope(string name, List<string> members, bool replaceExisting)
        {
            var r = new ComboResult { Name = name, Formula = "Envelope of " + members.First() + " .. " + members.Last() + " (" + members.Count + " combos)" };
            try
            {
                if (GetCombos().Contains(name))
                {
                    if (!replaceExisting) { r.Status = "Skipped: name already exists"; return r; }
                    if (_model.RespCombo.Delete(name) != 0) { r.Status = "Error: could not delete existing envelope"; return r; }
                }
                if (_model.RespCombo.Add(name, 1) != 0)   // 1 = Envelope
                { r.Status = "Error: ETABS refused to add the envelope"; return r; }
                foreach (var m in members)
                {
                    eCNameType type = eCNameType.LoadCombo;
                    if (_model.RespCombo.SetCaseList(name, ref type, m, 1.0) != 0)
                    { r.Status = "Error: could not add " + m; return r; }
                }
                r.Ok = true; r.Status = "Created";
            }
            catch (Exception ex) { r.Status = "Error: " + ex.Message; }
            return r;
        }
    }
}
