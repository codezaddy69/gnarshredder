using Microsoft.Win32;

namespace GnarShredder.Views.Dialogs {
    // Blocking project-picker dialog using OpenFolderDialog
    public class ProjectPickerDialog
    {
        public string SelectedPath { get; private set; } = string.Empty;
        public System.Windows.Window? Owner { get; set; }

        public bool? ShowDialog()
        {
            var dialog = new OpenFolderDialog
            {
                Title = "Select the project directory for GnarShredder"
            };

            var result = dialog.ShowDialog(Owner);
            if (result == true)
            {
                SelectedPath = dialog.FolderName;
                return true;
            }
            return false;
        }
    }
}
