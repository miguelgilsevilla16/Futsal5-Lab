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

namespace AnalizadorMatch.App
{
	static class Program
	{
		[STAThread]
		public static void Main (string[] args)
		{
			AppDomain.CurrentDomain.UnhandledException += (s, e) => WriteError (e.ExceptionObject as Exception);
			try {
				BuildAvaloniaApp ().StartWithClassicDesktopLifetime (args);
			} catch (Exception ex) {
				WriteError (ex);
				throw;
			}
		}

		/// <summary>Errores fatales a Documentos/AnalizadorMatch/error.log (sin consola en Windows).</summary>
		public static void WriteError (Exception ex)
		{
			try {
				string dir = System.IO.Path.Combine (Environment.GetFolderPath (Environment.SpecialFolder.Personal), "AnalizadorMatch");
				System.IO.Directory.CreateDirectory (dir);
				System.IO.File.AppendAllText (System.IO.Path.Combine (dir, "error.log"), DateTime.Now + "\n" + ex + "\n\n");
			} catch {
			}
		}

		public static AppBuilder BuildAvaloniaApp ()
		{
			return AppBuilder.Configure<App> ().UsePlatformDetect ().WithInterFont ().LogToTrace ();
		}
	}
}
