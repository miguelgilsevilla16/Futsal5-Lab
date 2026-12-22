//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.App.Views;
using NUnit.Framework;

namespace Tests.App
{
	/// <summary>
	/// Vista previa de diseño de la ventana completa con datos de EJEMPLO inyectados solo en
	/// esta prueba (la aplicación nunca muestra datos ficticios). Genera docs/desarrollo/diseno/fase3-vista-general.png.
	/// </summary>
	public class DesignPreview
	{
		static Avalonia.Svg.Skia.Svg Icon (string n) => new Avalonia.Svg.Skia.Svg (new Uri ("avares://AnalizadorMatch/")) { Path = "/Assets/icons/" + n + ".svg", Classes = { "icon" } };

		static Button Ic (string icon, string tip, bool on = false)
		{
			var b = new Button { Classes = { "ic" }, Content = Icon (icon) };
			ToolTip.SetTip (b, tip);
			if (on)
				b.Classes.Add ("on");
			return b;
		}

		static StackPanel H (double spacing, params Control[] c)
		{
			var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing };
			foreach (var x in c)
				sp.Children.Add (x);
			return sp;
		}

		static TextBlock T (string t, string cls = null, double size = 12)
		{
			var tb = new TextBlock { Text = t, FontSize = size, VerticalAlignment = VerticalAlignment.Center };
			if (cls != null)
				foreach (var c in cls.Split (' '))
					tb.Classes.Add (c);
			return tb;
		}

		static Border Swatch (string c) => new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius (1), Background = Brush.Parse (c), VerticalAlignment = VerticalAlignment.Center };

		static Border TreeRow (int indent, Control icon, string text, string meta = null, bool sel = false)
		{
			var d = new DockPanel { Height = 22, Margin = new Thickness (6 + indent * 18, 0, 8, 0) };
			if (meta != null) {
				var m = T (meta, "secondary mono", 11);
				DockPanel.SetDock (m, Dock.Right);
				d.Children.Add (m);
			}
			d.Children.Add (H (6, icon, T (text)));
			return new Border { Child = d, Background = sel ? Brush.Parse ("#334784CF") : Brushes.Transparent,
				BorderBrush = Brush.Parse ("#4784CF"), BorderThickness = new Thickness (sel ? 2 : 0, 0, 0, 0) };
		}

		static Button Tag (string name, string count, string key, string color, bool on = false)
		{
			var g = new Grid ();
			g.Children.Add (new Border { Classes = { "bar" }, Background = Brush.Parse (color) });
			g.Children.Add (new StackPanel { Margin = new Thickness (10, 0, 22, 0), VerticalAlignment = VerticalAlignment.Center, Children = {
					new TextBlock { Text = name, FontWeight = FontWeight.Medium }, T (count, on ? null : "secondary", 11) } });
			g.Children.Add (new Border { Classes = { "kbd" }, Child = new TextBlock { Text = key } });
			var b = new Button { Classes = { "tag" }, Content = g };
			if (on)
				b.Classes.Add ("on");
			return b;
		}

		static Control TagSection (string title, params Button[] tags)
		{
			var grid = new UniformGrid { Columns = 2, Margin = new Thickness (8, 4, 8, 4) };
			foreach (var t in tags) {
				t.Margin = new Thickness (0, 0, 4, 4);
				grid.Children.Add (t);
			}
			return new StackPanel { Children = { new TextBlock { Text = title, Classes = { "pane-title" }, Margin = new Thickness (8, 6, 0, 0) }, grid } };
		}

		static void Replace (Control placeholder, Control content)
		{
			var parent = (Panel)placeholder.Parent;
			int i = parent.Children.IndexOf (placeholder);
			parent.Children.RemoveAt (i);
			parent.Children.Insert (i, content);
		}

		static Control Court ()
		{
			// Pista de fútbol sala esquemática + dibujo táctico (flecha, foco)
			var c = new Canvas { Width = 640, Height = 340 };
			var line = Brush.Parse ("#40FFFFFF");
			c.Children.Add (new Rectangle { Width = 600, Height = 300, Stroke = line, StrokeThickness = 1.5, [Canvas.LeftProperty] = 20.0, [Canvas.TopProperty] = 20.0 });
			c.Children.Add (new Line { StartPoint = new Point (320, 20), EndPoint = new Point (320, 320), Stroke = line, StrokeThickness = 1.5 });
			c.Children.Add (new Ellipse { Width = 80, Height = 80, Stroke = line, StrokeThickness = 1.5, [Canvas.LeftProperty] = 280.0, [Canvas.TopProperty] = 130.0 });
			c.Children.Add (new Path { Data = Geometry.Parse ("M 20,110 A 70,70 0 0 1 90,170 A 70,70 0 0 1 20,230"), Stroke = line, StrokeThickness = 1.5 });
			c.Children.Add (new Path { Data = Geometry.Parse ("M 620,110 A 70,70 0 0 0 550,170 A 70,70 0 0 0 620,230"), Stroke = line, StrokeThickness = 1.5 });
			var blue = Brush.Parse ("#4784CF");
			c.Children.Add (new Path { Data = Geometry.Parse ("M 230,250 Q 330,140 450,160"), Stroke = blue, StrokeThickness = 2.5, StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 4, 3 } });
			c.Children.Add (new Path { Data = Geometry.Parse ("M 450,160 L 438,152 L 440,168 Z"), Fill = blue });
			c.Children.Add (new Ellipse { Width = 60, Height = 60, Stroke = Brush.Parse ("#E5E5E5"), StrokeThickness = 1.5, StrokeDashArray = new Avalonia.Collections.AvaloniaList<double> { 3, 2 }, [Canvas.LeftProperty] = 420.0, [Canvas.TopProperty] = 130.0 });
			foreach (var p in new[] { (230, 250, "#C25450"), (300, 200, "#C25450"), (380, 230, "#C25450"), (260, 120, "#C25450"), (430, 110, "#4E92A8"), (500, 200, "#4E92A8"), (560, 170, "#4E92A8") })
				c.Children.Add (new Ellipse { Width = 12, Height = 12, Fill = Brush.Parse (p.Item3), [Canvas.LeftProperty] = p.Item1 - 6.0, [Canvas.TopProperty] = p.Item2 - 6.0 });
			var osd = new Border { Background = Brush.Parse ("#B3000000"), Padding = new Thickness (6, 2), CornerRadius = new CornerRadius (2),
				Child = H (6, T ("00:23:14:08", "mono", 11), T ("· Ataque posicional · Nº 7 · Cámara principal", null, 11)) };
			osd.HorizontalAlignment = HorizontalAlignment.Left;
			osd.VerticalAlignment = VerticalAlignment.Top;
			osd.Margin = new Thickness (8);
			return new Grid { Children = { new Viewbox { Child = new Border { Background = Brush.Parse ("#1E2A33"), Child = c }, Stretch = Stretch.Uniform }, osd } };
		}

		static Control Timeline ()
		{
			var tracks = new[] { ("Salida de presión", "#5E9C5E", new[] { 3.0, 11, 19, 27, 34 }), ("Ataque posicional", "#4E92A8", new[] { 6.0, 14, 22, 31, 38, 44 }),
				("Transición", "#8A6DB0", new[] { 9.0, 24, 36 }), ("ABP · Banda", "#D3963B", new[] { 5.0, 13, 17, 29, 41 }),
				("Portero-jugador", "#C25450", new[] { 37.0 }), ("Posesión", "#777777", new double[0]) };
			var heads = new StackPanel { Width = 180 };
			var lanes = new StackPanel ();
			heads.Children.Add (new Border { Height = 22, BorderBrush = Brush.Parse ("#3B3B3B"), BorderThickness = new Thickness (0, 0, 1, 1) });
			var ruler = new Canvas { Height = 22 };
			for (int m = 0; m <= 40; m += 5)
				ruler.Children.Add (new TextBlock { Text = string.Format ("00:{0:00}:00", m), Classes = { "mono", "secondary" }, FontSize = 10, [Canvas.LeftProperty] = m * 28.0 + 2, [Canvas.TopProperty] = 4.0 });
			lanes.Children.Add (new Border { Height = 22, BorderBrush = Brush.Parse ("#3B3B3B"), BorderThickness = new Thickness (0, 0, 0, 1), Child = ruler });
			int i = 0;
			foreach (var tr in tracks) {
				var hd = new DockPanel { Height = 24, Margin = new Thickness (8, 0, 4, 0) };
				var btns = H (0, Ic (tr.Item1 == "ABP · Banda" ? "eye-off" : "eye", "Ocultar pista"), Ic (tr.Item1 == "Posesión" ? "lock" : "lock-open", "Bloquear pista"));
				DockPanel.SetDock (btns, Dock.Right);
				hd.Children.Add (btns);
				hd.Children.Add (H (6, Swatch (tr.Item2), T (tr.Item1)));
				heads.Children.Add (new Border { Child = hd, BorderBrush = Brush.Parse ("#2A2A2A"), BorderThickness = new Thickness (0, 0, 1, 1) });
				var lane = new Canvas { Height = 24, Background = Brush.Parse (i++ % 2 == 0 ? "#222222" : "#1F1F1F") };
				foreach (var e in tr.Item3)
					lane.Children.Add (new Border { Width = tr.Item1 == "Transición" ? 30 : 18, Height = 15, CornerRadius = new CornerRadius (2), Background = Brush.Parse (tr.Item2),
						Opacity = tr.Item1 == "ABP · Banda" ? .35 : .9, BorderBrush = e == 22 ? Brushes.White : Brush.Parse ("#55000000"), BorderThickness = new Thickness (1),
						[Canvas.LeftProperty] = e * 28.0, [Canvas.TopProperty] = 4.0 });
				if (tr.Item1 == "Posesión")
					foreach (var r in new[] { (0.0, 4.0), (8, 15), (21, 27), (33, 40) })
						lane.Children.Add (new Border { Width = (r.Item2 - r.Item1) * 28, Height = 15, Background = Brush.Parse ("#33FFFFFF"), CornerRadius = new CornerRadius (2), [Canvas.LeftProperty] = r.Item1 * 28, [Canvas.TopProperty] = 4.0 });
				lanes.Children.Add (new Border { Child = lane, BorderBrush = Brush.Parse ("#2A2A2A"), BorderThickness = new Thickness (0, 0, 0, 1) });
			}
			var lanesGrid = new Grid { Children = { lanes, new Rectangle { Width = 1, Fill = Brush.Parse ("#4784CF"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness (23.2 * 28, 0, 0, 0) } } };
			var body = new DockPanel ();
			DockPanel.SetDock (heads, Dock.Left);
			body.Children.Add (heads);
			body.Children.Add (lanesGrid);
			var tools = H (2, Ic ("scan", "Ajustar al evento (Shift+Z)"), Ic ("magnet", "Imán (N)", true), new Border { Width = 1, Height = 16, Background = Brush.Parse ("#3B3B3B"), Margin = new Thickness (4, 0) },
				Ic ("zoom-out", "Alejar (Ctrl+−)"), new Slider { Width = 110, Minimum = 1, Maximum = 10, Value = 4, VerticalAlignment = VerticalAlignment.Center }, Ic ("zoom-in", "Acercar (Ctrl++)"),
				new Border { Width = 24 }, T ("Selección: 00:22:58 – 00:23:21 (0:23)", "mono secondary", 11));
			tools.Margin = new Thickness (8, 0);
			tools.Height = 28;
			var root = new DockPanel ();
			DockPanel.SetDock (tools, Dock.Top);
			root.Children.Add (tools);
			root.Children.Add (body);
			return root;
		}

		[AvaloniaTest]
		public void RenderOverview ()
		{
			var vm = new MainWindowViewModel { ProjectName = "Fútbol sala · J12 · CD Norte – Atlético Sur", Status = "Vista previa de diseño · datos de ejemplo" };
			var w = new MainWindow { DataContext = vm, Width = 1600, Height = 900 };
			w.Show ();
			vm.ShowSectionCommand.Execute (AnalizadorMatch.App.ViewModels.Section.Analysis);
			Dispatcher.UIThread.RunJobs ();

			// Panel izquierdo
			var tree = new StackPanel { Margin = new Thickness (0, 4) };
			tree.Children.Add (TreeRow (0, Icon ("folder"), "Vídeos"));
			tree.Children.Add (TreeRow (1, Icon ("video"), "Cámara principal", "0:41:12"));
			tree.Children.Add (TreeRow (1, Icon ("video"), "Cámara táctica", "0:41:08"));
			tree.Children.Add (TreeRow (0, Icon ("folder-open"), "Listas de reproducción"));
			tree.Children.Add (TreeRow (1, Icon ("list-video"), "Salidas de presión", "7"));
			tree.Children.Add (TreeRow (2, Swatch ("#5E9C5E"), "00:03:12  Salida 3-1", "0:14"));
			tree.Children.Add (TreeRow (2, Swatch ("#5E9C5E"), "00:11:40  Salida 4-0", "0:11", true));
			tree.Children.Add (TreeRow (1, Icon ("list-video"), "ABP ofensivas", "9"));
			tree.Children.Add (TreeRow (1, Icon ("list-video"), "Portero-jugador", "4"));
			tree.Children.Add (TreeRow (0, Icon ("presentation"), "Presentaciones", "1"));
			var filters = new WrapPanel { ItemSpacing = 4, LineSpacing = 4, Margin = new Thickness (8) };
			foreach (var f in new[] { "1ª parte", "Nº 7", "Ataque" })
				filters.Children.Add (new Border { BorderBrush = Brush.Parse ("#3B3B3B"), BorderThickness = new Thickness (1), CornerRadius = new CornerRadius (3), Background = Brush.Parse ("#2C2C2C"), Padding = new Thickness (6, 2), Child = H (4, T (f, null, 11), Icon ("x")) });
			var left = new DockPanel ();
			var fHeader = new Border { Classes = { "pane-header" }, BorderThickness = new Thickness (0, 1, 0, 1), Child = new DockPanel { Children = { T ("FILTROS", "pane-title") } } };
			DockPanel.SetDock (filters, Dock.Bottom);
			DockPanel.SetDock (fHeader, Dock.Bottom);
			left.Children.Add (filters);
			left.Children.Add (fHeader);
			left.Children.Add (tree);
			Replace (w.FindControl<Control> ("LeftPlaceholder"), left);

			// Reproductor: herramientas + vídeo
			var tools = new StackPanel { Spacing = 2, Margin = new Thickness (4), Children = {
					Ic ("mouse-pointer-2", "Seleccionar (V)", true), Ic ("move-up-right", "Flecha (A)"), Ic ("minus", "Línea (L)"), Ic ("circle", "Elipse (E)"),
					Ic ("square", "Rectángulo (R)"), Ic ("pencil", "Lápiz (P)"), Ic ("type", "Texto (T)"), new Border { Height = 1, Background = Brush.Parse ("#3B3B3B"), Margin = new Thickness (4) },
					Ic ("flashlight", "Foco (S)"), Ic ("search", "Lupa (M)"), Ic ("triangle-right", "Ángulo (G)"), Ic ("ruler", "Medir (D)"),
					new Border { Height = 1, Background = Brush.Parse ("#3B3B3B"), Margin = new Thickness (4) }, Ic ("eraser", "Borrar (Supr)") } };
			var player = w.FindControl<Border> ("Player");
			var viewer = new DockPanel ();
			var toolsBorder = new Border { Classes = { "pane" }, Child = tools, BorderBrush = Brush.Parse ("#3B3B3B"), BorderThickness = new Thickness (0, 0, 1, 0) };
			DockPanel.SetDock (toolsBorder, Dock.Left);
			viewer.Children.Add (toolsBorder);
			viewer.Children.Add (Court ());
			player.Child = viewer;

			// Transporte
			var tb = w.FindControl<StackPanel> ("TransportBar");
			tb.Children.Clear ();
			foreach (var c in new Control[] { Ic ("skip-back", "Evento anterior (Inicio)"), Ic ("step-back", "Fotograma anterior (←)"), Ic ("play", "Reproducir (Espacio)"),
				Ic ("step-forward", "Fotograma siguiente (→)"), Ic ("skip-forward", "Evento siguiente (Fin)"), T ("00:23:14:08", "mono", 13),
				new ProgressBar { Width = 320, Value = 56, Height = 4, MinHeight = 4, Margin = new Thickness (8, 0), Foreground = Brush.Parse ("#4784CF"), VerticalAlignment = VerticalAlignment.Center },
				T ("00:41:12:00", "mono secondary"), new ComboBox { ItemsSource = new[] { "1×" }, SelectedIndex = 0, Height = 24, MinHeight = 24, Margin = new Thickness (8, 0, 0, 0) },
				Ic ("volume-2", "Volumen"), new ComboBox { ItemsSource = new[] { "Cámara principal" }, SelectedIndex = 0, Height = 24, MinHeight = 24 },
				Ic ("zoom-in", "Zoom (Z)"), Ic ("picture-in-picture-2", "Desacoplar"), Ic ("maximize", "Pantalla completa (F11)") })
				tb.Children.Add (c);
			((TextBlock)tb.Children [5]).Margin = new Thickness (8, 0);

			// Panel de etiquetado (fútbol sala)
			var score = new Grid { ColumnDefinitions = new ColumnDefinitions ("*,Auto,*"), Margin = new Thickness (8) };
			score.Children.Add (H (6, Swatch ("#C25450"), T ("CD Norte")));
			var n = T ("3 : 2", "mono", 18);
			n.FontWeight = FontWeight.SemiBold;
			Grid.SetColumn (n, 1);
			score.Children.Add (n);
			var away = H (6, T ("Atlético Sur"), Swatch ("#4E92A8"));
			away.HorizontalAlignment = HorizontalAlignment.Right;
			Grid.SetColumn (away, 2);
			score.Children.Add (away);
			var fouls = H (16, T ("Faltas: 3 · 5", "secondary", 11), T ("Tiempo muerto: 1 · 0", "secondary", 11));
			fouls.Margin = new Thickness (8, 0, 8, 6);
			var right = new StackPanel { Children = { score, fouls, new Border { Height = 1, Background = Brush.Parse ("#3B3B3B") },
					TagSection ("ATAQUE", Tag ("Salida de presión", "7 eventos", "S", "#5E9C5E", true), Tag ("Ataque posicional", "15 eventos", "A", "#4E92A8"),
						Tag ("Transición", "6 eventos", "T", "#8A6DB0"), Tag ("Portero-jugador 5x4", "2 eventos", "5", "#C25450")),
					TagSection ("DEFENSA", Tag ("Presión alta", "9 eventos", "H", "#B8B05A"), Tag ("Defensa 4x5", "1 evento", "4", "#C25450"),
						Tag ("Robo", "11 eventos", "R", "#B8B05A"), Tag ("Pérdida", "8 eventos", "P", "#999999")),
					TagSection ("ABP", Tag ("Banda corta", "4 eventos", "1", "#D3963B"), Tag ("Banda media", "3 eventos", "2", "#D3963B"),
						Tag ("Banda larga", "2 eventos", "3", "#D3963B"), Tag ("Córner", "5 eventos", "C", "#D3963B"),
						Tag ("Falta", "3 eventos", "F", "#D3963B"), Tag ("10 metros", "0 eventos", "D", "#D3963B")) } };
			Replace (w.FindControl<Control> ("RightPlaceholder"), new ScrollViewer { Content = right });

			Replace (w.FindControl<Control> ("TimelinePlaceholder"), Timeline ());

			Dispatcher.UIThread.RunJobs ();
			var frame = w.CaptureRenderedFrame ();
			Assert.That (frame, Is.Not.Null);
			string dir = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
			if (!string.IsNullOrEmpty (dir))
				frame.Save (System.IO.Path.Combine (dir, "vista-general.png"));
		}
	}
}
