using Microsoft.Win32;
using System.Windows.Forms;

namespace GnarShredder.Views.Dialogs {
    // Blocking project-picker dialog using OpenFolderDialog
    public class ProjectPickerDialog
    {
        public string SelectedPath { get; private set; } = string.Empty;
        public System.Windows.Window? Owner { get; set; }

        public bool? ShowDialog()
        {
var dialog = new FolderBrowserDialog
{
    Description = "Select the project directory for GnarShredder",
    ShowNewFolderButton = true
};

var result = dialog.ShowDialog();
if (result == DialogResult.OK)
{
    SelectedPath = dialog.SelectedPath;
    return true;
}
            return false;
        }
    }
}
