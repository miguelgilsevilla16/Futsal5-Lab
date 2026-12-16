//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Svg.Skia;
using Avalonia.Threading;
using NUnit.Framework;

namespace Tests.App
{
	/// <summary>Hoja de componentes del tema, renderizada con los estilos reales (documentación visual).</summary>
	public class ComponentGallery
	{
		static TextBlock Label (string t) => new TextBlock { Text = t.ToUpperInvariant (), Classes = { "pane-title" }, Margin = new Thickness (0, 12, 0, 6) };

		static Avalonia.Svg.Skia.Svg Icon (string name) => new Avalonia.Svg.Skia.Svg (new Uri ("avares://AnalizadorMatch/")) { Path = "/Assets/icons/" + name + ".svg", Classes = { "icon" } };

		static Button Ic (string icon, string tip, bool on = false, bool enabled = true)
		{
			var b = new Button { Classes = { "ic" }, Content = Icon (icon), IsEnabled = enabled };
			ToolTip.SetTip (b, tip);
			if (on)
				b.Classes.Add ("on");
			return b;
		}

		static Button Text (string t, string icon = null, string cls = null, bool enabled = true, string pseudo = null)
		{
			var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
			if (icon != null)
				sp.Children.Add (Icon (icon));
			sp.Children.Add (new TextBlock { Text = t });
			var b = new Button { Content = sp, IsEnabled = enabled };
			if (cls != null)
				b.Classes.Add (cls);
			if (pseudo != null)
				((IPseudoClasses)b.Classes).Set (pseudo, true);
			return b;
		}

		static Button Tag (string name, string count, string key, string color, bool on = false)
		{
			var g = new Grid ();
			g.Children.Add (new Border { Classes = { "bar" }, Background = Brush.Parse (color) });
			g.Children.Add (new StackPanel { Margin = new Thickness (10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Children = {
					new TextBlock { Text = name, FontWeight = FontWeight.Medium, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness (0, 0, 22, 0) },
					new TextBlock { Text = count, Classes = { on ? "" : "secondary" }, FontSize = 11 } } });
			g.Children.Add (new Border { Classes = { "kbd" }, Child = new TextBlock { Text = key } });
			var b = new Button { Classes = { "tag" }, Content = g, Width = 150 };
			if (on)
				b.Classes.Add ("on");
			return b;
		}

		static StackPanel Row (params Control[] c)
		{
			var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
			foreach (var x in c)
				sp.Children.Add (x);
			return sp;
		}

		[AvaloniaTest]
		public void RenderGallery ()
		{
			var root = new StackPanel { Margin = new Thickness (16) };
			root.Children.Add (Label ("Botones de acción"));
			root.Children.Add (Row (Text ("Renderizar", "film", "primary"), Text ("Exportar", "file-output"),
				Text ("Hover", "file-output", pseudo: ":pointerover"), Text ("Pulsado", "file-output", pseudo: ":pressed"),
				Text ("Deshabilitado", "file-output", enabled: false), Text ("Nueva lista", "list-plus")));

			root.Children.Add (Label ("Herramientas de dibujo y análisis (seleccionada en azul)"));
			root.Children.Add (Row (Ic ("mouse-pointer-2", "Seleccionar (V)", true), Ic ("move-up-right", "Flecha (A)"), Ic ("minus", "Línea (L)"),
				Ic ("circle", "Elipse (E)"), Ic ("square", "Rectángulo (R)"), Ic ("pencil", "Lápiz (P)"), Ic ("type", "Texto (T)"),
				Ic ("flashlight", "Foco (S)"), Ic ("search", "Lupa (M)"), Ic ("triangle-right", "Ángulo (G)"), Ic ("ruler", "Medir (D)"), Ic ("eraser", "Borrar (Supr)")));

			root.Children.Add (Label ("Controles de reproducción"));
			var tc = new TextBlock { Text = "00:58:40:12", Classes = { "mono" }, FontSize = 13, Margin = new Thickness (8, 0), VerticalAlignment = VerticalAlignment.Center };
			var dur = new TextBlock { Text = "01:34:12:00", Classes = { "mono", "secondary" }, VerticalAlignment = VerticalAlignment.Center };
			var speed = new ComboBox { ItemsSource = new[] { "0,25×", "0,5×", "1×", "2×" }, SelectedIndex = 2, Height = 24, MinHeight = 24, Margin = new Thickness (8, 0, 0, 0) };
			root.Children.Add (new Border { Classes = { "pane" }, Padding = new Thickness (8, 5), Child = Row (Ic ("skip-back", "Evento anterior"), Ic ("step-back", "Fotograma anterior (←)"),
				Ic ("play", "Reproducir (Espacio)"), Ic ("step-forward", "Fotograma siguiente (→)"), Ic ("skip-forward", "Evento siguiente"), tc, dur, speed,
				Ic ("volume-2", "Volumen"), Ic ("zoom-in", "Zoom (Z)"), Ic ("picture-in-picture-2", "Desacoplar"), Ic ("maximize", "Pantalla completa (F11)")) });

			root.Children.Add (Label ("Botones de etiquetado (activo con borde azul)"));
			var tags = new WrapPanel { ItemSpacing = 4, LineSpacing = 4, Width = 640, HorizontalAlignment = HorizontalAlignment.Left };
			tags.Children.Add (Tag ("Salida de presión", "7 eventos", "S", "#5E9C5E", true));
			tags.Children.Add (Tag ("Ataque posicional", "15 eventos", "A", "#4E92A8"));
			tags.Children.Add (Tag ("Transición", "6 eventos", "T", "#8A6DB0"));
			tags.Children.Add (Tag ("Banda corta", "4 eventos", "1", "#D3963B"));
			tags.Children.Add (Tag ("Banda media", "3 eventos", "2", "#D3963B"));
			tags.Children.Add (Tag ("Banda larga", "2 eventos", "3", "#D3963B"));
			tags.Children.Add (Tag ("Córner", "5 eventos", "C", "#D3963B"));
			tags.Children.Add (Tag ("Portero-jugador 5x4", "2 eventos", "5", "#C25450"));
			root.Children.Add (tags);

			root.Children.Add (Label ("Cabeceras de panel y pestañas"));
			var header = new Border { Classes = { "pane-header" }, Width = 300, Background = (IBrush)Application.Current.FindResource ("AmPanelBrush"),
				Child = new DockPanel { Children = { new TextBlock { Text = "ETIQUETADO · FÚTBOL SALA", Classes = { "pane-title" } } } } };
			var tabs = Row (new RadioButton { Classes = { "tab" }, Content = "Proyectos", GroupName = "g" }, new RadioButton { Classes = { "tab" }, Content = "Análisis", GroupName = "g", IsChecked = true },
				new RadioButton { Classes = { "tab" }, Content = "Paneles", GroupName = "g" });
			tabs.Height = 32;
			root.Children.Add (Row (header, new Border { Width = 24 }, tabs));

			var w = new Window { Width = 900, Height = 560, Content = root };
			w.Show ();
			Dispatcher.UIThread.RunJobs ();
			var frame = w.CaptureRenderedFrame ();
			Assert.That (frame, Is.Not.Null);
			string dir = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
			if (!string.IsNullOrEmpty (dir))
				frame.Save (Path.Combine (dir, "componentes.png"));
		}
	}
}
