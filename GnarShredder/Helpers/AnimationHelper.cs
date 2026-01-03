using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace GnarShredder.Helpers
{
    public static class AnimationHelper
    {
        public static UIElement CreateVortex(string processingText)
        {
            // Create a canvas for the vortex
            var canvas = new Canvas { Width = 50, Height = 50 };

            // Create vortex particles (simple ellipses)
            for (int i = 0; i < 8; i++)
            {
                var ellipse = new Ellipse
                {
                    Width = 4,
                    Height = 4,
                    Fill = new SolidColorBrush(Colors.White),
                    Opacity = 0.7
                };

                // Position in circle
                var angle = i * 45 * Math.PI / 180;
                var radius = 20;
                Canvas.SetLeft(ellipse, 25 + radius * Math.Cos(angle));
                Canvas.SetTop(ellipse, 25 + radius * Math.Sin(angle));

                canvas.Children.Add(ellipse);

                // Animate rotation
                var rotateTransform = new RotateTransform();
                ellipse.RenderTransform = rotateTransform;
                ellipse.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);

                var animation = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(2))
                {
                    RepeatBehavior = RepeatBehavior.Forever
                };
                rotateTransform.BeginAnimation(RotateTransform.AngleProperty, animation);
            }

            // Add text
            var textBlock = new TextBlock
            {
                Text = processingText,
                Foreground = new SolidColorBrush(Colors.White),
                FontSize = 12,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            // Combine in a stack panel
            var stackPanel = new StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Vertical,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center
            };
            stackPanel.Children.Add(canvas);
            stackPanel.Children.Add(textBlock);

            return stackPanel;
        }
    }
}