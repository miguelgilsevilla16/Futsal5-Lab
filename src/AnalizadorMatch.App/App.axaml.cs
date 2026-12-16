//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.App.Views;

namespace AnalizadorMatch.App
{
	public class App : Application
	{
		public override void Initialize ()
		{
			AvaloniaXamlLoader.Load (this);
		}

		public override void OnFrameworkInitializationCompleted ()
		{
			if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
				desktop.MainWindow = new MainWindow { DataContext = new MainWindowViewModel (
					new ProjectsViewModel (new AppServices (), path => new AnalizadorMatch.Multimedia.GStreamer.GstDiscoverer ().DiscoverFile (path)),
					new PlayerViewModel (() => new AnalizadorMatch.Multimedia.GStreamer.GstPlayer ())) { FrameSourceFactory = path => new AnalizadorMatch.App.Scoreboard.GstFrameSource (path) } };
			base.OnFrameworkInitializationCompleted ();
		}
	}
}
