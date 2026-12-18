using System;
using System.IO;
using System.Linq;
using AnalizadorMatch.App.Storage;
using AnalizadorMatch.Core.Common;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Core.Store.Templates;
using NUnit.Framework;

namespace AnalizadorMatch.App.Tests
{
	[TestFixture]
	public class TestStorage
	{
		string dir;

		[SetUp]
		public void SetUp () => dir = Path.Combine (Path.GetTempPath (), "am-store-" + Guid.NewGuid ());

		[TearDown]
		public void TearDown ()
		{
			foreach (var d in new [] { dir, dir + ".backup" })
				if (Directory.Exists (d))
					Directory.Delete (d, true);
		}

		static Project NewProject (string local)
		{
			var p = new Project { Description = new ProjectDescription { LocalName = local, VisitorName = "B" } };
			p.Description.ProjectID = p.ID;
			return p;
		}

		[Test]
		public void SavesListsReopensAndRemovesProjects ()
		{
			var store = new ProjectStore (dir);
			var p = NewProject ("A");
			store.AddProject (p);
			Assert.That (File.Exists (Path.Combine (dir, p.ID.ToString ())), "un fichero por proyecto con su id");

			var again = new ProjectStore (dir);
			Assert.That (again.GetAllProjects ().Single ().LocalName, Is.EqualTo ("A"));
			Assert.That (again.GetProject (p.ID).Description.LocalName, Is.EqualTo ("A"));
			Assert.That (again.Exists (p));

			Assert.That (again.RemoveProject (p.ID));
			Assert.That (new ProjectStore (dir).GetAllProjects (), Is.Empty);
			Assert.Throws<ProjectNotFoundException> (() => again.GetProject (p.ID));
		}

		[Test]
		public void RebuildsIndexFromProjectFilesOfOlderVersions ()
		{
			// Carpeta de una versión anterior: proyectos por id y un índice antiguo con otro formato
			Directory.CreateDirectory (dir);
			var p = NewProject ("Viejo");
			Serializer.Save (p, Path.Combine (dir, p.ID.ToString ()));
			File.WriteAllText (Path.Combine (dir, Path.GetFileName (dir)), "{ indice antiguo }");

			var store = new ProjectStore (dir);
			Assert.That (store.GetAllProjects ().Single ().LocalName, Is.EqualTo ("Viejo"));
			Assert.That (Directory.Exists (dir + ".backup"), "primera apertura: copia de seguridad");
			// El índice guardado se vuelve a leer (no se reconstruye): la copia no se repite hasta pasados 5 días
			Directory.Delete (dir + ".backup", true);
			Assert.That (new ProjectStore (dir).GetAllProjects ().Single ().LocalName, Is.EqualTo ("Viejo"));
			Assert.That (Directory.Exists (dir + ".backup"), Is.False);
		}

		[Test]
		public void TemplatesUseFileNameAndKeepSystemReadOnly ()
		{
			var store = new TemplateStore<Team> (dir, Constants.TEAMS_TEMPLATE_EXT, n => Team.DefaultTemplate (5));
			var sys = Team.DefaultTemplate (5);
			sys.Name = "Sistema";
			store.Register (sys);

			store.Copy ("Sistema", "Mio");
			Assert.That (File.Exists (Path.Combine (dir, "Mio" + Constants.TEAMS_TEMPLATE_EXT)));
			Assert.That (store.Exists ("Mio") && !store.IsSystem ("Mio") && store.IsSystem ("Sistema"));
			Assert.That (store.Load ("Mio").Static, Is.False);
			Assert.That (store.TemplatesNames, Is.EquivalentTo (new [] { "Mio", "Sistema" }));

			store.Load ("Sistema").Name = "cambiado";
			Assert.That (store.IsSystem ("Sistema"), "se entrega una copia");

			store.Delete ("Sistema");   // del sistema: no se borra
			store.Delete ("Mio");
			Assert.That (store.TemplatesNames, Is.EquivalentTo (new [] { "Sistema" }));
			Assert.Throws<InvalidTemplateFilenameException> (() => store.Save (new Team { Name = "a/b" }));
		}
	}
}
