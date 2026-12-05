using System;
using System.Windows.Forms;
using ETABSv1;

// ETABS looks for a public class named "cPlugin" inside the namespace you type
// as "Plugin Name" in Tools > Add/Show Plug-Ins. Here that name is: EtabsTools
// Built for ETABS 22 / 23 (.NET 8 plugin).
namespace EtabsTools
{
    public class cPlugin : cPluginContract
    {
        public int Info(ref string Text)
        {
            Text = "ETABS Tools — Load Combinations (ECP). Created by Ahmed Elsayed.";
            return 0;
        }

        public void Main(ref cSapModel SapModel, ref cPluginCallback ISapPlugin)
        {
            int ret = 0;
            try
            {
                License.Result lic;
                if (!License.EnsureAllowed(out lic)) return;   // not on the access list -> activation window was shown

                using (var f = new CombosForm(new ComboBuilder(SapModel)))
                    f.ShowDialog();
            }
            catch (Exception ex)
            {
                ret = 1;
                MessageBox.Show(ex.ToString(), "ETABS Tools - error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                // Must always be called, otherwise ETABS stays waiting for the plugin.
                ISapPlugin.Finish(ret);
            }
        }
    }
}
