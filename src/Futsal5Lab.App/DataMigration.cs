//
//  Copyright (C) 2026 Futsal5 Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.IO;

namespace Futsal5Lab.App
{
	/// <summary>La app se llamaba AnalizadorMatch: sus carpetas de datos (partidos, plantillas, preferencias,
	/// registro y caché del marcador) pasan a las del nombre nuevo la primera vez que se abre.</summary>
	public static class DataMigration
	{
		public const string OLD_NAME = "Analizador" + "Match", NEW_NAME = "Futsal5Lab";

		public static void Run ()
		{
			Move (Environment.SpecialFolder.Personal);
			Move (Environment.SpecialFolder.LocalApplicationData);
		}

		static void Move (Environment.SpecialFolder root)
		{
			try {
				string baseDir = Environment.GetFolderPath (root);
				if (!string.IsNullOrEmpty (baseDir))
					Move (Path.Combine (baseDir, OLD_NAME), Path.Combine (baseDir, NEW_NAME));
			} catch (Exception ex) {
				Program.WriteError (ex);
			}
		}

		/// <summary>Mueve la carpeta antigua si la nueva aún no existe. Devuelve true si la movió.
		/// Si no se puede mover (p. ej. otra app la tiene abierta), la deja como está: no se pierde nada.</summary>
		public static bool Move (string oldDir, string newDir)
		{
			if (!Directory.Exists (oldDir) || Directory.Exists (newDir))
				return false;
			try {
				Directory.Move (oldDir, newDir);
				return true;
			} catch (Exception ex) {
				Program.WriteError (ex);
				return false;
			}
		}
	}
}
