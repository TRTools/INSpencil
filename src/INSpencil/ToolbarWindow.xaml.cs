using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using WF = System.Windows.Forms;

namespace INSpencil
{
    /// <summary>Small vertical floating toolbar (Epic Pen style).</summary>
    public partial class ToolbarWindow : Window
    {
        readonly Session session;
        IntPtr hwnd;
        readonly ToggleButton[] shapeButtons = new ToggleButton[5];
        static readonly Tool[] ShapeTools = { Tool.Line, Tool.Arrow, Tool.Rectangle, Tool.Ellipse, Tool.Cloud };

        public ToolbarWindow(Session s)
        {
            session = s;
            InitializeComponent();

            Grip.MouseLeftButtonDown += (o, e) =>
            {
                ClosePopups();
                try { DragMove(); } catch { }
                SavePosition();
            };

            BtnCursor.Click += (o, e) => session.SetTool(Tool.Cursor);
            BtnPen.Click += (o, e) => session.SetTool(Tool.Pen);
            BtnHighlighter.Click += (o, e) => session.SetTool(Tool.Highlighter);
            BtnEraser.Click += (o, e) => session.SetTool(Tool.Eraser);
            BtnText.Click += (o, e) => session.SetTool(Tool.Text);
            BtnShapes.Click += (o, e) =>
            {
                if (!Session.IsShape(session.Tool))
                    session.SetTool(session.LastShape);
                Refresh();
                Open(PopShapes);
            };
            BtnColor.Click += (o, e) => { BuildColorFlyout(); Open(PopColor); };
            BtnUndo.Click += (o, e) => session.Undo();
            BtnRedo.Click += (o, e) => session.Redo();
            BtnClear.Click += (o, e) => session.Clear();
            BtnSnap.Click += (o, e) => { BuildSnapFlyout(); Open(PopSnap); };
            BtnBoard.Click += (o, e) => { BuildBoardFlyout(); Refresh(); Open(PopBoard); };
            BtnMore.Click += (o, e) => { BuildMoreFlyout(); Open(PopMore); };

            BuildShapesFlyout();
            SetTips();

            session.Changed += Refresh;
            SourceInitialized += (o, e) =>
            {
                hwnd = new WindowInteropHelper(this).Handle;
                // clicks on the toolbar must not take the focus away from your app
                Native.SetExFlag(hwnd, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE, true);
            };
            Loaded += (o, e) =>
            {
                PlaceInitial();
                Refresh();
            };
        }

        void SetTips()
        {
            Tip(BtnCursor, "Cursor: use your apps, the ink stays on screen", "Cursor");
            Tip(BtnPen, "Pen", "Pen");
            Tip(BtnHighlighter, "Highlighter", "Highlighter");
            Tip(BtnEraser, "Eraser", "Eraser");
            Tip(BtnText, "Text: click on the screen and type", "Text");
            Tip(BtnShapes, "Shapes. Hold Shift for straight lines, squares and circles", null);
            Tip(BtnColor, "Colour and size", null);
            Tip(BtnUndo, "Undo", "Undo");
            Tip(BtnRedo, "Redo", "Redo");
            Tip(BtnClear, "Clear all ink", "Clear");
            Tip(BtnSnap, "Screenshot: full screen or select an area. Saved to the Desktop and copied to the clipboard", null);
            Tip(BtnBoard, "Whiteboard and blackboard", null);
            Tip(BtnMore, "Menu", null);
        }

        void Tip(FrameworkElement el, string text, string action)
        {
            string key = action == null ? "" : session.S.HotkeyFor(action);
            el.ToolTip = string.IsNullOrEmpty(key) || key == "None" ? text : text + "  (" + key + ")";
        }

        // ------------------------------------------------------------- position
        void PlaceInitial()
        {
            Rect wa = SystemParameters.WorkArea;
            double left = session.S.ToolbarLeft, top = session.S.ToolbarTop;
            bool valid = !double.IsNaN(left) && !double.IsNaN(top)
                && left > SystemParameters.VirtualScreenLeft - 20
                && top > SystemParameters.VirtualScreenTop - 20
                && left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 40
                && top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 40;
            if (!valid)
            {
                left = wa.Right - ActualWidth - 8;
                top = wa.Top + Math.Max(0, (wa.Height - ActualHeight) / 2);
            }
            Left = left;
            Top = top;
        }

        void SavePosition()
        {
            session.S.ToolbarLeft = Left;
            session.S.ToolbarTop = Top;
            session.S.Save();
        }

        // --------------------------------------------------------------- popups
        public void ClosePopups()
        {
            PopShapes.IsOpen = false;
            PopColor.IsOpen = false;
            PopBoard.IsOpen = false;
            PopMore.IsOpen = false;
            PopSnap.IsOpen = false;
        }

        void Open(Popup p)
        {
            bool wasOpen = p.IsOpen;
            ClosePopups();
            if (wasOpen)
                return;   // second click closes the flyout
            p.Placement = OpenToLeft() ? PlacementMode.Left : PlacementMode.Right;
            p.IsOpen = true;
        }

        bool OpenToLeft()
        {
            if (hwnd == IntPtr.Zero)
                return false;
            Native.RECT r;
            Native.GetWindowRect(hwnd, out r);
            WF.Screen sc = WF.Screen.FromHandle(hwnd);
            double scale = 1.0;
            var src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
                scale = src.CompositionTarget.TransformToDevice.M11;
            return r.Right + 260 * scale > sc.WorkingArea.Right;
        }

        // --------------------------------------------------------------- shapes
        void BuildShapesFlyout()
        {
            ShapesPanel.Children.Clear();
            string[] names = { "Line", "Arrow", "Rectangle", "Ellipse", "Cloud" };
            for (int i = 0; i < ShapeTools.Length; i++)
            {
                Tool t = ShapeTools[i];
                var b = new ToggleButton { Style = (Style)FindResource("ToolButton") };
                b.Content = new Path { Data = (Geometry)FindResource(IconKey(t)), Style = (Style)FindResource("IconPath") };
                Tip(b, names[i], names[i]);
                b.Click += (o, e) =>
                {
                    session.SetTool(t);
                    PopShapes.IsOpen = false;
                };
                shapeButtons[i] = b;
                ShapesPanel.Children.Add(b);
            }
        }

        static string IconKey(Tool t)
        {
            switch (t)
            {
                case Tool.Line: return "IcoLine";
                case Tool.Rectangle: return "IcoRect";
                case Tool.Ellipse: return "IcoEllipse";
                case Tool.Cloud: return "IcoCloud";
                default: return "IcoArrow";
            }
        }

        // ---------------------------------------------------------- colour/size
        void BuildColorFlyout()
        {
            SwatchGrid.Children.Clear();
            Color current = session.CurrentColor;
            foreach (Color c in Session.Palette)
            {
                Color col = c;
                bool selected = col == current;
                var dot = new Ellipse
                {
                    Width = 22,
                    Height = 22,
                    Fill = new SolidColorBrush(col),
                    StrokeThickness = selected ? 2.5 : 1,
                };
                dot.SetResourceReference(Shape.StrokeProperty, selected ? "AccentBrush" : "BorderBrush");
                var b = new Button { Style = (Style)FindResource("BarButton"), Content = dot, ToolTip = Settings.ToHex(col) };
                b.Click += (o, e) =>
                {
                    session.SetColor(col);
                    BuildColorFlyout();
                };
                SwatchGrid.Children.Add(b);
            }

            SizePanel.Children.Clear();
            int[] sizes = session.CurrentSizes;
            int currentSize = session.CurrentSize;
            for (int i = 0; i < sizes.Length; i++)
            {
                int size = sizes[i];
                FrameworkElement content;
                if (session.Tool == Tool.Text)
                {
                    var t = new TextBlock { Text = "A", FontWeight = FontWeights.SemiBold, FontSize = 10 + i * 4, VerticalAlignment = VerticalAlignment.Center };
                    t.SetResourceReference(TextBlock.ForegroundProperty, "GlyphBrush");
                    content = t;
                }
                else
                {
                    double d = 4 + 14.0 * i / Math.Max(1, sizes.Length - 1);
                    var e = new Ellipse { Width = d, Height = d };
                    e.SetResourceReference(Shape.FillProperty, "GlyphBrush");
                    content = e;
                }
                var b = new Button { Style = (Style)FindResource("BarButton"), Content = content, ToolTip = size + " px" };
                if (size == currentSize)
                    b.SetResourceReference(BackgroundProperty, "AccentTileBrush");
                b.Click += (o, e2) =>
                {
                    session.SetSize(size);
                    BuildColorFlyout();
                };
                SizePanel.Children.Add(b);
            }
        }

        // ----------------------------------------------------------- screenshot
        void BuildSnapFlyout()
        {
            SnapPanel.Children.Clear();
            SnapPanel.Children.Add(MenuRow("Full screen", "Screenshot", false, () => { ClosePopups(); Screenshot.Take(session); }));
            SnapPanel.Children.Add(MenuRow("Select area", "ScreenshotArea", false, () => { ClosePopups(); Screenshot.TakeArea(session); }));
        }

        // ---------------------------------------------------------------- board
        void BuildBoardFlyout()
        {
            BoardPanel.Children.Clear();
            BoardPanel.Children.Add(MenuRow("Whiteboard", "Whiteboard", session.Board == Board.White, () => { session.SetBoard(Board.White); ClosePopups(); }));
            BoardPanel.Children.Add(MenuRow("Blackboard", "Blackboard", session.Board == Board.Black, () => { session.SetBoard(Board.Black); ClosePopups(); }));
        }

        // ----------------------------------------------------------------- menu
        void BuildMoreFlyout()
        {
            MorePanel.Children.Clear();
            MorePanel.Children.Add(MenuRow("Hide ink", "HideInk", session.InkHidden, () => { session.SetInkHidden(!session.InkHidden); ClosePopups(); }));
            MorePanel.Children.Add(MenuRow("Screenshot: full screen", "Screenshot", false, () => { ClosePopups(); Screenshot.Take(session); }));
            MorePanel.Children.Add(MenuRow("Screenshot: select area", "ScreenshotArea", false, () => { ClosePopups(); Screenshot.TakeArea(session); }));
            MorePanel.Children.Add(MenuRow("Hide toolbar (ghost mode)", "Ghost", false, () => { ClosePopups(); session.SetGhost(true); }));
            MorePanel.Children.Add(MenuRow("Highlight cursor", "CursorHighlight", session.S.CursorHighlight, () => { session.SetCursorHighlight(!session.S.CursorHighlight); ClosePopups(); }));
            MorePanel.Children.Add(MenuRow("Dark theme", null, session.S.Dark, () => { session.SetDark(!session.S.Dark); ClosePopups(); }));
            MorePanel.Children.Add(new Rectangle { Style = (Style)FindResource("BarSeparator") });
            MorePanel.Children.Add(MenuRow("Hotkeys and settings...", null, false, () => { ClosePopups(); OpenSettingsFile(); }));
            MorePanel.Children.Add(MenuRow("Exit INSpencil", null, false, () => { ClosePopups(); session.Exit(); }));
        }

        Button MenuRow(string text, string action, bool isChecked, Action click)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var check = new Path
            {
                Data = (Geometry)FindResource("IcoCheck"),
                Width = 14,
                Height = 14,
                Stretch = Stretch.Uniform,
                Visibility = isChecked ? Visibility.Visible : Visibility.Hidden,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            check.SetResourceReference(Shape.FillProperty, "AccentBrush");
            grid.Children.Add(check);

            var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(label, 1);
            grid.Children.Add(label);

            string key = action == null ? "" : session.S.HotkeyFor(action);
            if (!string.IsNullOrEmpty(key) && key != "None")
            {
                var k = new TextBlock { Text = key, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
                k.SetResourceReference(TextBlock.ForegroundProperty, "SubtleBrush");
                Grid.SetColumn(k, 2);
                grid.Children.Add(k);
            }

            var b = new Button { Style = (Style)FindResource("MenuRow"), Content = grid };
            b.Click += (o, e) => click();
            return b;
        }

        void OpenSettingsFile()
        {
            session.S.Save();
            try
            {
                Process.Start("notepad.exe", "\"" + Settings.FilePath + "\"");
                session.Tray?.Balloon("Hotkey changes apply after you restart INSpencil.");
            }
            catch { }
        }

        // -------------------------------------------------------------- refresh
        public void Refresh()
        {
            Tool t = session.Tool;
            BtnCursor.IsChecked = t == Tool.Cursor;
            BtnPen.IsChecked = t == Tool.Pen;
            BtnHighlighter.IsChecked = t == Tool.Highlighter;
            BtnEraser.IsChecked = t == Tool.Eraser;
            BtnText.IsChecked = t == Tool.Text;
            BtnShapes.IsChecked = Session.IsShape(t);
            ShapeIcon.Data = (Geometry)FindResource(IconKey(session.LastShape));
            for (int i = 0; i < ShapeTools.Length; i++)
                if (shapeButtons[i] != null)
                    shapeButtons[i].IsChecked = t == ShapeTools[i];
            ColorDot.Fill = new SolidColorBrush(session.CurrentColor);
            BtnUndo.IsEnabled = session.CanUndo;
            BtnRedo.IsEnabled = session.CanRedo;
            BtnBoard.IsChecked = session.Board != Board.None;
        }
    }
}
