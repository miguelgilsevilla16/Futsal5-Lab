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
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Futsal5Lab.App;
using Futsal5Lab.App.ViewModels;
using Futsal5Lab.App.Views;
using Futsal5Lab.Core.Store;
using NUnit.Framework;

namespace Tests.App
{
	/// <summary>Primera versión (22/12/2026): versión visible, avisos de error y de versión nueva.</summary>
	public class TestAppInfo
	{
		string dir;

		[SetUp]
		public void SetUp () => dir = Path.Combine (Path.GetTempPath (), "am-info-" + Guid.NewGuid ().ToString ("N"));

		[TearDown]
		public void TearDown ()
		{
			if (Directory.Exists (dir))
				Directory.Delete (dir, true);
		}

		[Test]
		public void VersionMatchesTheReleaseNotes ()
		{
			var root = new DirectoryInfo (AppContext.BaseDirectory);
			while (root != null && !File.Exists (Path.Combine (root.FullName, "docs", "NOTAS-VERSION.md")))
				root = root.Parent;
			Assert.That (root, Is.Not.Null, "docs/NOTAS-VERSION.md");
			Assert.That (File.ReadLines (Path.Combine (root.FullName, "docs", "NOTAS-VERSION.md")).First (), Is.EqualTo ("# Futsal5 Lab " + AppInfo.VersionText));
		}

		// Cambio de nombre (22/12/2026): los datos de AnalizadorMatch pasan a Futsal5Lab y los ficheros guardados se siguen leyendo
		[Test]
		public void OldDataFolderIsMovedOnceAndOldFilesStillLoad ()
		{
			string oldDir = Path.Combine (dir, DataMigration.OLD_NAME), newDir = Path.Combine (dir, DataMigration.NEW_NAME);
			Directory.CreateDirectory (oldDir);
			File.WriteAllText (Path.Combine (oldDir, "preferencias.json"), "{}");
			Assert.That (DataMigration.Move (oldDir, newDir), Is.True);
			Assert.That (File.Exists (Path.Combine (newDir, "preferencias.json")), Is.True);
			Assert.That (Directory.Exists (oldDir), Is.False);
			Assert.That (DataMigration.Move (oldDir, newDir), Is.False, "solo la primera vez");

			// Un equipo guardado con los nombres antiguos (y uno de LongoMatch) se carga con los tipos nuevos
			foreach (var prefix in new [] { "Analizador" + "Match", "LongoMatch" }) {
				var team = Futsal5Lab.Core.Store.Templates.Team.DefaultTemplate (2);
				var ms = new MemoryStream ();
				Futsal5Lab.Core.Common.Serializer.Save (team, ms);
				string json = System.Text.Encoding.UTF8.GetString (ms.ToArray ()).Replace ("Futsal5Lab.", prefix + ".");
				Assert.That (json, Does.Contain (prefix + ".Core"));
				var back = Futsal5Lab.Core.Common.Serializer.Load<Futsal5Lab.Core.Store.Templates.Team> (new MemoryStream (System.Text.Encoding.UTF8.GetBytes (json)));
				Assert.That (back.List.Count, Is.EqualTo (2), prefix);
			}
		}

		[Test]
		public void NewerReleaseIsDetectedFromGitHubAnswer ()
		{
			var v1 = new Version (1, 0, 0);
			Assert.That (Updater.Parse ("{\"tag_name\":\"v1.1.0\",\"html_url\":\"https://x/r/v1.1.0\"}", v1), Is.EqualTo (new ReleaseInfo ("1.1.0", "https://x/r/v1.1.0", null, null, null)));
			Assert.That (Updater.Parse ("{\"tag_name\":\"v1.0.0\"}", v1), Is.Null, "misma versión");
			Assert.That (Updater.Parse ("{\"tag_name\":\"v0.9\"}", v1), Is.Null, "más antigua");
			Assert.That (Updater.Parse ("{\"message\":\"Not Found\"}", v1), Is.Null, "repositorio privado o sin releases");
			Assert.That (Updater.Parse ("no es json", v1), Is.Null);
		}

		[AvaloniaTest]
		public async Task OneClickUpdateDownloadsVerifiesLaunchesAndCloses ()
		{
			var saved = (AppInfo.FetchLatest, Updater.IsInstalled, Updater.DownloadFile, Updater.DownloadText, Updater.Launch, Updater.Shutdown);
			try {
				const string NAME = "Futsal5Lab-9.0.0-setup-win64.exe";
				var bytes = new byte [] { 1, 2, 3 };
				string good = Convert.ToHexString (System.Security.Cryptography.SHA256.HashData (bytes)).ToLowerInvariant ();
				string sums = good + "  " + NAME + "\n";
				bool closed = false, accept = true;
				System.Diagnostics.ProcessStartInfo launched = null;
				AppInfo.FetchLatest = () => Task.FromResult ("{\"tag_name\":\"v9.0.0\",\"html_url\":\"https://x/v9\",\"assets\":[" +
					"{\"name\":\"" + NAME + "\",\"browser_download_url\":\"https://x/setup\"}," +
					"{\"name\":\"SHA256SUMS.txt\",\"browser_download_url\":\"https://x/sums\"}]}");
				Updater.DownloadText = (u, ct) => Task.FromResult (sums);
				Updater.DownloadFile = (u, path, pr, ct) => File.WriteAllBytesAsync (path, bytes, ct);
				Updater.Launch = psi => { launched = psi; return accept; };
				Updater.Shutdown = () => closed = true;
				var projects = new ProjectsViewModel (new AppServices (dir), p => new MediaFile { FilePath = p, Duration = new Time (60000), HasVideo = true });
				var vm = new MainWindowViewModel (projects);

				Updater.IsInstalled = () => false;
				await vm.CheckForUpdates ();
				Assert.That (vm.UpdateAction, Is.EqualTo ("Descargar"), "la portable abre la página");
				Updater.IsInstalled = () => true;
				await vm.CheckForUpdates ();
				Assert.That (vm.UpdateAction, Is.EqualTo ("Actualizar"));

				// Suma distinta: no se lanza nada ni se cierra la app
				sums = new string ('0', 64) + "  " + NAME;
				await vm.OpenUpdateCommand.ExecuteAsync (null);
				Assert.That (launched, Is.Null);
				Assert.That (closed, Is.False);
				Assert.That (vm.UpdateNotice, Does.Contain ("no coincide"));
				// Sin suma publicada tampoco
				sums = "";
				await vm.OpenUpdateCommand.ExecuteAsync (null);
				Assert.That (launched, Is.Null);

				// Permiso denegado en Windows: la app sigue abierta
				sums = good + "  " + NAME;
				accept = false;
				await vm.OpenUpdateCommand.ExecuteAsync (null);
				Assert.That (closed, Is.False);
				Assert.That (vm.UpdateNotice, Does.Contain ("cancelada"));

				accept = true;
				await vm.OpenUpdateCommand.ExecuteAsync (null);
				Assert.That (closed, Is.True);
				Assert.That (launched.Arguments, Does.StartWith ("/S /UPDATE /PID=").And.Contain (" /D="));
				Assert.That (Updater.StartInfo ("x.exe", "C:\\Program Files\\Futsal5Lab\\", 7).Arguments, Is.EqualTo ("/S /UPDATE /PID=7 /D=C:\\Program Files\\Futsal5Lab"));
			} finally {
				(AppInfo.FetchLatest, Updater.IsInstalled, Updater.DownloadFile, Updater.DownloadText, Updater.Launch, Updater.Shutdown) = saved;
			}
		}

		[Test]
		public void CrashOfPreviousSessionIsDetectedOnce ()
		{
			Directory.CreateDirectory (dir);
			Assert.That (Program.PreviousSessionCrashed (dir), Is.False, "primer arranque");
			Program.SessionClosed (dir);
			Assert.That (Program.PreviousSessionCrashed (dir), Is.False, "la anterior se cerró bien");
			// Sin cierre normal y con un error escrito después de abrir
			System.Threading.Thread.Sleep (20);
			File.WriteAllText (Path.Combine (dir, "error.log"), "fallo");
			Assert.That (Program.PreviousSessionCrashed (dir), Is.True);
			Assert.That (Program.PreviousSessionCrashed (dir), Is.False, "se avisa una vez");
		}

		[AvaloniaTest]
		public async Task UpdateAndErrorNoticesShowInTheStatusBar ()
		{
			var previous = AppInfo.FetchLatest;
			try {
				AppInfo.FetchLatest = () => Task.FromResult ("{\"tag_name\":\"v9.0.0\",\"html_url\":\"https://example.org/v9\"}");
				var projects = new ProjectsViewModel (new AppServices (dir), p => new MediaFile { FilePath = p, Duration = new Time (60000), HasVideo = true });
				var vm = new MainWindowViewModel (projects);
				var w = new MainWindow { DataContext = vm, Width = 1366, Height = 768 };
				w.Show ();
				Assert.That (vm.AboutText, Does.Contain (AppInfo.VersionText).And.Contain ("GPL"));

				await vm.CheckForUpdates ();
				Dispatcher.UIThread.RunJobs ();
				Assert.That (vm.UpdateNotice, Is.EqualTo ("Hay una versión nueva: 9.0.0"));
				Assert.That (w.FindControl<Border> ("UpdateBar").IsVisible, Is.True);
				vm.DismissUpdateCommand.Execute (null);

				vm.Prefs.CheckUpdates = false;
				await vm.CheckForUpdates ();
				Assert.That (vm.UpdateNotice, Is.Null, "desactivado en preferencias");
				Assert.That (PreferencesViewModel.Load (projects.Services.BaseDir).CheckUpdates, Is.False, "se guarda");

				vm.ReportError (new InvalidOperationException ("prueba"));
				Dispatcher.UIThread.RunJobs ();
				Assert.That (w.FindControl<Border> ("ErrorBar").IsVisible, Is.True);
				Assert.That (vm.ErrorNotice, Does.Contain ("prueba"));
				vm.DismissErrorCommand.Execute (null);
				Assert.That (vm.ErrorNotice, Is.Null);
			} finally {
				AppInfo.FetchLatest = previous;
			}
		}
	}
}
