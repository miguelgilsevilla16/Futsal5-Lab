//
//  Copyright (C) 2026 Futsal5Lab contributors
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
using Futsal5Lab.Core.Common;
using Futsal5Lab.Core.Store;

namespace Futsal5Lab.App.Storage
{
	/// <summary>
	/// Proyectos guardados en una carpeta: un fichero JSON por proyecto, con su id como nombre (el mismo formato que
	/// ya tenían los proyectos), y un índice con sus descripciones para listar sin abrir cada proyecto. Si falta el
	/// índice (primera vez o carpetas de versiones anteriores), se reconstruye leyendo los proyectos. Cada 5 días se
	/// copia la carpeta entera a «carpeta.backup».
	/// </summary>
	public class ProjectStore
	{
		public const string INDEX = "indice.json";
		static readonly TimeSpan BACKUP_EVERY = TimeSpan.FromDays (5);

		readonly string dir;
		readonly string indexPath;
		ProjectIndex index;

		public class ProjectIndex
		{
			public DateTime LastBackup { get; set; }
			public List<ProjectDescription> Projects { get; set; } = new List<ProjectDescription> ();
		}

		public ProjectStore (string dir)
		{
			this.dir = dir;
			indexPath = Path.Combine (dir, INDEX);
			Directory.CreateDirectory (dir);
			try {
				if (File.Exists (indexPath))
					index = Serializer.Load<ProjectIndex> (indexPath);
			} catch (Exception ex) {
				Log.Exception (ex);   // índice dañado: se reconstruye
			}
			if (index == null)
				Reload ();
			if (index.LastBackup + BACKUP_EVERY < DateTime.UtcNow)
				Backup ();
		}

		string FileOf (Guid id) => Path.Combine (dir, id.ToString ());

		/// <summary>Reconstruye el índice leyendo cada proyecto (ficheros cuyo nombre es un id).</summary>
		public void Reload ()
		{
			var last = index?.LastBackup ?? DateTime.MinValue;
			index = new ProjectIndex { LastBackup = last };
			foreach (var file in Directory.GetFiles (dir)) {
				if (!Guid.TryParse (Path.GetFileName (file), out _))
					continue;
				try {
					index.Projects.Add (Serializer.Load<Project> (file).Description);
				} catch (Exception ex) {
					Log.Exception (ex);
				}
			}
			SaveIndex ();
		}

		void SaveIndex ()
		{
			try {
				Serializer.Save (index, indexPath);
			} catch (Exception ex) {
				Log.Exception (ex);
			}
		}

		public List<ProjectDescription> GetAllProjects () => index.Projects.ToList ();

		public bool Exists (Project project) => index.Projects.Any (d => d.ProjectID == project.ID) && File.Exists (FileOf (project.ID));

		public Project GetProject (Guid id)
		{
			string file = FileOf (id);
			if (!File.Exists (file))
				throw new ProjectNotFoundException (file);
			try {
				return Serializer.Load<Project> (file);
			} catch (Exception ex) {
				throw new ProjectDeserializationException (ex);
			}
		}

		/// <summary>Guarda el proyecto (nuevo o existente) y actualiza su descripción en el índice.</summary>
		public void AddProject (Project project)
		{
			project.Description.LastModified = DateTime.UtcNow;
			// Se escribe en un temporal y se sustituye: un fallo a mitad no deja el proyecto a medias
			string file = FileOf (project.ID), tmp = file + ".tmp";
			Serializer.Save (project, tmp);
			File.Move (tmp, file, true);
			index.Projects.RemoveAll (d => d.ProjectID == project.ID);
			index.Projects.Add (project.Description);
			SaveIndex ();
		}

		public void UpdateProject (Project project)
		{
			project.ConsolidateDescription ();
			// El marcador del original solo cuenta eventos de puntuación; en fútbol sala los goles son «Gol a favor»
			// y «Gol en contra». Sin esto la lista de proyectos y la temporada mostraban siempre (0-0).
			if (project.Timeline != null) {
				project.Description.LocalGoals += project.Timeline.Count (e => e.EventType?.Name == ViewModels.Lineups.GOAL_FOR);
				project.Description.VisitorGoals += project.Timeline.Count (e => e.EventType?.Name == ViewModels.Lineups.GOAL_AGAINST);
			}
			AddProject (project);
		}

		/// <summary>Pasa un partido a otro equipo analizado sin tocar su fecha de modificación.</summary>
		public void SetAnalyzedTeam (Guid id, Guid team)
		{
			var p = GetProject (id);
			if (p == null)
				return;
			var modified = p.Description.LastModified;
			p.Description.AnalyzedTeam = team;
			string file = FileOf (p.ID), tmp = file + ".tmp";
			Serializer.Save (p, tmp);
			File.Move (tmp, file, true);
			p.Description.LastModified = modified;
			index.Projects.RemoveAll (d => d.ProjectID == id);
			index.Projects.Add (p.Description);
			SaveIndex ();
		}

		public bool RemoveProject (Guid id)
		{
			string file = FileOf (id);
			if (File.Exists (file))
				File.Delete (file);
			bool removed = index.Projects.RemoveAll (d => d.ProjectID == id) > 0;
			SaveIndex ();
			return removed;
		}

		/// <summary>Copia de seguridad de toda la carpeta en «carpeta.backup» (sustituye la anterior).</summary>
		public bool Backup ()
		{
			try {
				string backup = dir.TrimEnd (Path.DirectorySeparatorChar) + ".backup";
				if (Directory.Exists (backup))
					Directory.Delete (backup, true);
				Directory.CreateDirectory (backup);
				foreach (var file in Directory.GetFiles (dir))
					File.Copy (file, Path.Combine (backup, Path.GetFileName (file)));
				index.LastBackup = DateTime.UtcNow;
				SaveIndex ();
				return true;
			} catch (Exception ex) {
				Log.Exception (ex);
				return false;
			}
		}
	}
}
