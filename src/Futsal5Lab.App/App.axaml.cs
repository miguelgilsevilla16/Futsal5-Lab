//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Futsal5Lab.App.ViewModels;
using Futsal5Lab.App.Views;

namespace Futsal5Lab.App
{
	public class App : Application
	{
		public override void Initialize ()
		{
			AvaloniaXamlLoader.Load (this);
		}

		public override void OnFrameworkInitializationCompleted ()
		{
			if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
				var vm = new MainWindowViewModel (
					new ProjectsViewModel (new AppServices (), path => new Futsal5Lab.Multimedia.GStreamer.GstDiscoverer ().DiscoverFile (path)),
					new PlayerViewModel (() => new Futsal5Lab.Multimedia.GStreamer.GstPlayer ())) { FrameSourceFactory = path => new Futsal5Lab.App.Scoreboard.GstFrameSource (path) };
				desktop.MainWindow = new MainWindow { DataContext = vm };
				// Un error en la interfaz no cierra la app: se registra y se avisa en la barra de estado
				Avalonia.Threading.Dispatcher.UIThread.UnhandledException += (s, e) => {
					Program.WriteError (e.Exception);
					vm.ReportError (e.Exception);
					e.Handled = true;
				};
				if (Program.PreviousSessionCrashed ())
					vm.ReportPreviousCrash ();
				desktop.Exit += (s, e) => {
					vm.SavePendingTemplates ();
					Program.SessionClosed ();
				};
				_ = vm.CheckForUpdates ();
			}
			base.OnFrameworkInitializationCompleted ();
		}
	}
}
