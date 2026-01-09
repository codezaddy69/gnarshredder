using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using System.Windows.Media;
using GnarShredder.Models.Core;
using GnarShredder.ViewModels.Shared;

namespace GnarShredder.ViewModels
{
    public class OptionsViewModel : ViewModelBase
    {
        private readonly AppConfig _config;

    public OptionsViewModel(AppConfig config)
    {
        _config = config;
        System.Console.WriteLine($"[DEBUG] OptionsViewModel created with config: GeminiCliPath='{_config.GeminiCliPath}', ProjectDirectory='{_config.ProjectDirectory}'");
    }

        public AppConfig Config
    {
        get
        {
            System.Console.WriteLine($"[DEBUG] OptionsViewModel.Config getter called");
            return _config;
        }
    }

        // Commands for color picking
        public RelayCommand PickUserBubbleColorCommand => new RelayCommand(PickUserBubbleColor);
        public RelayCommand PickAiBubbleColorCommand => new RelayCommand(PickAiBubbleColor);
        public RelayCommand PickUserTextColorCommand => new RelayCommand(PickUserTextColor);
        public RelayCommand PickAiTextColorCommand => new RelayCommand(PickAiTextColor);

        private void PickUserBubbleColor()
        {
            PickColor(_config.UserBubbleColor, color => _config.UserBubbleColor = color);
        }

        private void PickAiBubbleColor()
        {
            PickColor(_config.AiBubbleColor, color => _config.AiBubbleColor = color);
        }

        private void PickUserTextColor()
        {
            PickColor(_config.UserTextColor, color => _config.UserTextColor = color);
        }

        private void PickAiTextColor()
        {
            PickColor(_config.AiTextColor, color => _config.AiTextColor = color);
        }

        private void PickColor(string currentHex, Action<string> setColor)
        {
            var colorDialog = new ColorDialog();
            if (!string.IsNullOrEmpty(currentHex) && currentHex.StartsWith("#"))
            {
                try
                {
                    var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(currentHex);
                    colorDialog.Color = System.Drawing.Color.FromArgb(color.R, color.G, color.B);
                }
                catch { }
            }

            if (colorDialog.ShowDialog() == DialogResult.OK)
            {
                var selectedColor = colorDialog.Color;
                var hex = $"#{selectedColor.R:X2}{selectedColor.G:X2}{selectedColor.B:X2}";
                setColor(hex);
            }
        }
    }
}