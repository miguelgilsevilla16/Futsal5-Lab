//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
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
				// Pantalla de carga: se ve al momento; la ventana principal se prepara después (motor de vídeo, partidos)
				// Motor de vídeo y complementos en segundo plano: abrir el primer partido ya no congela la ventana
				System.Threading.Tasks.Task.Run (Futsal5Lab.Multimedia.GStreamer.GstPreload.Run);
				var splash = new SplashWindow ();
				desktop.MainWindow = splash;
				splash.Show ();
				var shown = System.Diagnostics.Stopwatch.StartNew ();
				Avalonia.Threading.Dispatcher.UIThread.Post (() => Start (desktop, splash, shown), Avalonia.Threading.DispatcherPriority.Background);
			}
			base.OnFrameworkInitializationCompleted ();
		}

		/// <summary>Tiempo mínimo de la pantalla de carga: si la app arranca muy rápido, que no sea un parpadeo.</summary>
		const int SPLASH_MIN_MS = 1200;

		/// <summary>Restauración pendiente y copia de seguridad automática. Devuelve un aviso si algo falla; la app abre igual.</summary>
		public static string PrepareData (string baseDir, DateTime now)
		{
			if (!System.IO.Directory.Exists (baseDir))
				return null; // primera vez: no hay nada que copiar
			try {
				Storage.BackupService.ApplyPendingRestore (baseDir, now);
			} catch (Exception ex) {
				Program.WriteError (ex);
				return "No se ha podido restaurar la copia (los datos siguen como estaban): " + ex.Message;
			}
			try {
				var prefs = PreferencesViewModel.Load (baseDir);
				string dir = string.IsNullOrWhiteSpace (prefs.BackupDir) ? Storage.BackupService.DefaultDir (baseDir) : prefs.BackupDir;
				if (Storage.BackupService.IsDue (dir, prefs.BackupEveryDays, now))
					Storage.BackupService.Create (baseDir, dir, now);
				return null;
			} catch (Exception ex) {
				Program.WriteError (ex);
				return "No se ha podido hacer la copia de seguridad automática: " + ex.Message;
			}
		}

		async void Start (IClassicDesktopStyleApplicationLifetime desktop, SplashWindow splash, System.Diagnostics.Stopwatch shown)
		{
			{
				// Antes de cargar los datos: restauración pedida y copia automática (así ningún guardado se cruza con ellas)
				string dataNotice = await System.Threading.Tasks.Task.Run (() => PrepareData (AppServices.DefaultBaseDir, DateTime.Now));
				var vm = new MainWindowViewModel (
					new ProjectsViewModel (new AppServices (), path => new Futsal5Lab.Multimedia.GStreamer.GstDiscoverer ().DiscoverFile (path)),
					new PlayerViewModel (() => new Futsal5Lab.Multimedia.GStreamer.GstPlayer ())) { FrameSourceFactory = path => new Futsal5Lab.App.Scoreboard.GstFrameSource (path) };
				// Se empieza en «Mis equipos»: hay que entrar en un equipo para ver sus partidos
				vm.RequireTeam = true;
				vm.Section = Section.MyTeams;
				var main = new MainWindow { DataContext = vm };
				if (shown.ElapsedMilliseconds < SPLASH_MIN_MS)
					await System.Threading.Tasks.Task.Delay (SPLASH_MIN_MS - (int)shown.ElapsedMilliseconds);
				desktop.MainWindow = main;
				main.Show ();
				splash.Close ();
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
					vm.Player?.Close ();
					Program.SessionClosed ();
					// Todo está guardado (cada cambio se guarda al momento): se sale ya. Antes el proceso
					// seguía unos segundos vivo tras cerrar la ventana y no dejaba volver a abrir ni actualizar.
					System.Environment.Exit (0);
				};
				if (dataNotice != null)
					vm.ErrorNotice = dataNotice;
				_ = vm.CheckForUpdates ();
			}
		}
	}
}
