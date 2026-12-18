//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Interfaces;

namespace AnalizadorMatch.App.Storage
{
	/// <summary>
	/// Plantillas (paneles o equipos) guardadas como un fichero por plantilla en una carpeta, con la extensión de
	/// siempre (.lct paneles, .ltt equipos). El nombre de la plantilla es el del fichero. Las plantillas del sistema
	/// viven en memoria, son de solo lectura y se entregan como copia.
	/// </summary>
	public class TemplateStore<T> : ITemplateProvider<T> where T : ITemplate
	{
		readonly string dir, ext;
		readonly List<T> system = new List<T> ();
		readonly Func<string, T> createDefault;

		/// <param name="createDefault">Crea una plantilla nueva por defecto con ese nombre (para Create).</param>
		public TemplateStore (string dir, string ext, Func<string, T> createDefault)
		{
			this.dir = dir;
			this.ext = ext;
			this.createDefault = createDefault;
			Directory.CreateDirectory (dir);
		}

		string PathOf (string name)
		{
			if (!SafePaths.IsSafeFileName (name))
				throw new InvalidTemplateFilenameException (name.Intersect (Path.GetInvalidFileNameChars ()).ToList ());
			return SafePaths.Combine (dir, name, ext);
		}

		T Read (string file)
		{
			var t = Serializer.LoadSafe<T> (file);
			t.Name = Path.GetFileNameWithoutExtension (file);
			return t;
		}

		public bool IsSystem (string name) => system.Any (t => t.Name == name);

		public bool Exists (string name) => SafePaths.IsSafeFileName (name) && File.Exists (PathOf (name));

		/// <summary>Plantillas guardadas y, después, copias de las del sistema.</summary>
		public List<T> Templates {
			get {
				var list = new List<T> ();
				foreach (var file in Directory.GetFiles (dir, "*" + ext)) {
					try {
						list.Add (Read (file));
					} catch (Exception ex) {
						Log.Exception (ex);
					}
				}
				list.AddRange (system.Select (Cloner.Clone));
				return list;
			}
		}

		public List<string> TemplatesNames => Templates.Select (t => t.Name).ToList ();

		public T Load (string name)
		{
			var s = system.FirstOrDefault (t => t.Name == name);
			if (s != null)
				return Cloner.Clone (s);
			if (!Exists (name))
				throw new TemplateNotFoundException<T> (name);
			return Read (PathOf (name));
		}

		public T LoadFile (string filename) => Serializer.LoadSafe<T> (filename);

		public void Save (T template) => Serializer.Save (template, PathOf (template.Name));

		public void Update (T template) => Save (template);

		public void Register (T template) => system.Add (template);

		public void Copy (string orig, string copy)
		{
			var t = Load (orig);
			t.ID = Guid.NewGuid ();
			t.Name = copy;
			t.Static = false;
			Save (t);
		}

		public void Delete (string templateName)
		{
			try {
				if (!IsSystem (templateName) && Exists (templateName))
					File.Delete (PathOf (templateName));
			} catch (Exception ex) {
				Log.Exception (ex);
			}
		}

		/// <summary>Registra una plantilla del sistema nueva, por defecto, con ese nombre.</summary>
		public void Create (string templateName, params object [] list)
		{
			var t = createDefault (templateName);
			t.Name = templateName;
			t.Static = true;
			Register (t);
		}
	}
}
