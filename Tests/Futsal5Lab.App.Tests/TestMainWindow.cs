//
//  Copyright (C) 2026 Futsal5Lab contributors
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
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Futsal5Lab.App.ViewModels;
using Futsal5Lab.App.Views;
using NUnit.Framework;

[assembly: AvaloniaTestApplication (typeof (Tests.App.TestAppBuilder))]

namespace Tests.App
{
	public class TestAppBuilder
	{
		public static AppBuilder BuildAvaloniaApp () => AppBuilder.Configure<Futsal5Lab.App.App> ()
			.UseSkia ().UseHeadless (new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).WithInterFont ();
	}

	public class TestMainWindow
	{
		static (MainWindow, MainWindowViewModel) Open ()
		{
			var vm = new MainWindowViewModel ();
			var w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
			w.Show ();
			return (w, vm);
		}

		[AvaloniaTest]
		public void ThemeTokensMatchDesignSystem ()
		{
			var app = Application.Current;
			Assert.That (app.FindResource ("AmBg"), Is.EqualTo (Color.Parse ("#181818")));
			Assert.That (app.FindResource ("AmPanel"), Is.EqualTo (Color.Parse ("#222222")));
			Assert.That (app.FindResource ("AmControl"), Is.EqualTo (Color.Parse ("#2C2C2C")));
			Assert.That (app.FindResource ("AmBorder"), Is.EqualTo (Color.Parse ("#3B3B3B")));
			Assert.That (app.FindResource ("AmText"), Is.EqualTo (Color.Parse ("#E5E5E5")));
			Assert.That (app.FindResource ("AmText2"), Is.EqualTo (Color.Parse ("#999999")));
			Assert.That (app.FindResource ("AmAccent"), Is.EqualTo (Color.Parse ("#19C3AC")), "turquesa de la marca");
			Assert.That (app.FindResource ("AmAccentStrong"), Is.EqualTo (Color.Parse ("#0B7F73")));
			Assert.That (app.FindResource ("AmPlayer"), Is.EqualTo (Color.Parse ("#101010")));
			Assert.That (((CornerRadius)app.FindResource ("AmRadius")).TopLeft, Is.LessThanOrEqualTo (4));
		}

		[AvaloniaTest]
		public void StartsWithoutFakeData ()
		{
			var (w, vm) = Open ();
			Assert.That (vm.HasProject, Is.False);
			Assert.That (w.FindControl<TextBlock> ("ProjectLabel").Text, Is.EqualTo ("Ningún proyecto abierto"));
			Assert.That (vm.UndoCommand.CanExecute (null), Is.False, "nada que deshacer");
			Assert.That (w.Title, Is.EqualTo ("Futsal5 Lab"));
		}

		[AvaloniaTest]
		public void NavigationTabsAndShortcutsSwitchSections ()
		{
			var (w, vm) = Open ();
			Assert.That (w.FindControl<Control> ("Workspace").IsVisible, Is.False);
			w.FindControl<RadioButton> ("TabAnalysis").Command.Execute (Section.Analysis);
			Assert.That (vm.Section, Is.EqualTo (Section.Analysis));
			Assert.That (w.FindControl<Control> ("Workspace").IsVisible, Is.True);
			w.KeyPressQwerty (PhysicalKey.Digit4, RawInputModifiers.Control);
			Assert.That (vm.Section, Is.EqualTo (Section.Teams));
			Assert.That (w.FindControl<RadioButton> ("TabTeams").IsChecked, Is.True);
		}

		[AvaloniaTest]
		public void PanelsCollapseAndRestoreTheirSize ()
		{
			var (w, vm) = Open ();
			vm.ShowSectionCommand.Execute (Section.Analysis);
			var ws = w.FindControl<Grid> ("Workspace");
			ws.ColumnDefinitions [0].Width = new GridLength (300); // como si el usuario lo hubiera redimensionado
			w.KeyPressQwerty (PhysicalKey.F1, RawInputModifiers.None);
			Assert.That (vm.LeftPaneVisible, Is.False);
			Assert.That (ws.ColumnDefinitions [0].Width.Value, Is.EqualTo (0));
			w.KeyPressQwerty (PhysicalKey.F1, RawInputModifiers.None);
			Assert.That (ws.ColumnDefinitions [0].Width.Value, Is.EqualTo (300), "restores the user's size");
			w.KeyPressQwerty (PhysicalKey.F3, RawInputModifiers.None);
			w.KeyPressQwerty (PhysicalKey.F4, RawInputModifiers.None);
			Assert.That (vm.RightPaneVisible || vm.TimelineVisible, Is.False);
			Assert.That (ws.RowDefinitions [2].Height.Value, Is.EqualTo (0));
		}

		[AvaloniaTest]
		public void RendersScreenshot ()
		{
			var (w, vm) = Open ();
			vm.ShowSectionCommand.Execute (Section.Analysis);
			Dispatcher.UIThread.RunJobs ();
			var frame = w.CaptureRenderedFrame ();
			Assert.That (frame, Is.Not.Null);
			string dir = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
			if (!string.IsNullOrEmpty (dir))
				frame.Save (Path.Combine (dir, "ventana-principal.png"));
		}
	
		[AvaloniaTest]
		public void SplashShowsTheLogoWhileLoading ()
		{
			var splash = new SplashWindow ();
			splash.Show ();
			Assert.That (splash.FindControl<TextBlock> ("SplashText").Text, Is.EqualTo ("Cargando…"));
			Assert.That (splash.Icon, Is.Not.Null, "icono de la barra de tareas");
			string shots = System.Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
			if (!string.IsNullOrEmpty (shots))
				splash.CaptureRenderedFrame ().Save (System.IO.Path.Combine (shots, "carga.png"));
			splash.Close ();
		}
	}
}
