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

namespace Futsal5Lab.App
{
	static class Program
	{
		[STAThread]
		public static void Main (string[] args)
		{
			AppDomain.CurrentDomain.UnhandledException += (s, e) => WriteError (e.ExceptionObject as Exception);
			WaitForPrevious (args);
			DataMigration.Run ();
			System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (s, e) => { WriteError (e.Exception); e.SetObserved (); };
			try {
				BuildAvaloniaApp ().StartWithClassicDesktopLifetime (args);
			} catch (Exception ex) {
				WriteError (ex);
				throw;
			}
		}

		public const string WAIT_ARG = "--esperar=";

		/// <summary>Reinicio (tras restaurar una copia): espera a que la app anterior termine de guardar y salir.</summary>
		static void WaitForPrevious (string [] args)
		{
			foreach (string a in args) {
				if (!a.StartsWith (WAIT_ARG) || !int.TryParse (a.Substring (WAIT_ARG.Length), out int pid))
					continue;
				try {
					System.Diagnostics.Process.GetProcessById (pid).WaitForExit (15000);
				} catch (ArgumentException) {
					// ya ha terminado
				}
			}
		}

		/// <summary>Errores a Documentos/Futsal5Lab/error.log (sin consola en Windows).</summary>
		public static void WriteError (Exception ex)
		{
			try {
				string dir = ViewModels.AppInfo.LogDir;
				System.IO.Directory.CreateDirectory (dir);
				System.IO.File.AppendAllText (System.IO.Path.Combine (dir, "error.log"),
					DateTime.Now + " · versión " + ViewModels.AppInfo.VersionText + "\n" + ex + "\n\n");
			} catch {
			}
		}

		/// <summary>Al arrancar: true si la sesión anterior no se cerró bien y dejó un error en el registro.
		/// «sesion.abierta» existe mientras la app está abierta; se borra al cerrar normalmente.</summary>
		public static bool PreviousSessionCrashed (string dir = null)
		{
			try {
				dir ??= ViewModels.AppInfo.LogDir;
				string open = System.IO.Path.Combine (dir, "sesion.abierta"), log = System.IO.Path.Combine (dir, "error.log");
				bool crashed = System.IO.File.Exists (open) && System.IO.File.Exists (log) &&
					System.IO.File.GetLastWriteTimeUtc (log) > System.IO.File.GetLastWriteTimeUtc (open);
				System.IO.Directory.CreateDirectory (dir);
				System.IO.File.WriteAllText (open, DateTime.Now.ToString ("o"));
				return crashed;
			} catch {
				return false;
			}
		}

		public static void SessionClosed (string dir = null)
		{
			try {
				System.IO.File.Delete (System.IO.Path.Combine (dir ?? ViewModels.AppInfo.LogDir, "sesion.abierta"));
			} catch {
			}
		}

		public static AppBuilder BuildAvaloniaApp ()
		{
			return AppBuilder.Configure<App> ().UsePlatformDetect ().WithInterFont ().LogToTrace ();
		}
	}
}
