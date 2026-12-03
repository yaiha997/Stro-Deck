using System;
using System.Drawing;
using System.Windows.Forms;
namespace StroDeck
{
    internal static class UiControlTests
    {
        static void Assert(bool ok,string name) {if(!ok)throw new Exception(name);}
        [STAThread]
        static int Main()
        {
            Application.EnableVisualStyles();
            using(Form host=new Form())
            using(DarkCombo selector=new DarkCombo())
            using(DarkStepper stepper=new DarkStepper())
            {
                selector.Items.AddRange(new string[]{"Open app","Send keys","No action"});
                int selectionEvents=0;selector.SelectedIndexChanged+=delegate{selectionEvents++;};
                selector.SelectedIndex=1;Assert(selector.Text=="Send keys","Selected text");
                selector.SelectedIndex=1;Assert(selectionEvents==1,"No duplicate event");
                selector.SelectedIndex=2;Assert(selectionEvents==2,"Change event");
                Assert(!(selector is object && typeof(ComboBox).IsAssignableFrom(selector.GetType())),"No native combo");
                stepper.Minimum=2;stepper.Maximum=6;stepper.Value=4;
                stepper.Value=999;Assert(stepper.Value==6,"Upper clamp");
                stepper.Value=-1;Assert(stepper.Value==2,"Lower clamp");
                host.Controls.Add(selector);host.Controls.Add(stepper);
                selector.Size=new Size(280,40);stepper.Size=new Size(96,34);host.CreateControl();
                using(Bitmap b=new Bitmap(280,40))selector.DrawToBitmap(b,new Rectangle(0,0,280,40));
                Console.WriteLine("Managed selector and stepper tests passed.");
            }
            return 0;
        }
    }
}
