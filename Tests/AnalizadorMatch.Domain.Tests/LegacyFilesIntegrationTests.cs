using System;
using System.IO;
using System.Linq;
using AnalizadorMatch.Domain.Legacy;
using AnalizadorMatch.Domain.Models;
using NUnit.Framework;

namespace AnalizadorMatch.Domain.Tests
{
	[TestFixture]
	public class LegacyFilesIntegrationTests
	{
		private string GetFixturePath(string filename)
		{
			// Try to find the fixtures folder relative to the test assembly or project
			var baseDir = AppContext.BaseDirectory;
			// In local dev, it might be in ../../../Tests/AnalizadorMatch.Core.Tests/Fixtures/
			// But we know the absolute path in this environment
			var path = Path.Combine("C:\\Users\\Usuario\\Desktop\\AnalisisMatch\\Tests\\AnalizadorMatch.Core.Tests\\Fixtures", filename);
			if (!File.Exists(path)) {
				// Fallback to relative path from workspace root
				path = Path.Combine("Tests", "AnalizadorMatch.Core.Tests", "Fixtures", filename);
			}
			return path;
		}

		[Test]
		public void Import_Real_Futsal_Board_Lct()
		{
			string path = GetFixturePath("futsal.lct");
			if (!File.Exists(path)) Assert.Ignore("Fixture futsal.lct not found");

			var board = LegacyJsonImporter.ImportBoard(path);

			Assert.That(board, Is.Not.Null);
			Assert.That(board.Name, Is.EqualTo("futsal").IgnoreCase);
			Assert.That(board.Buttons.Count, Is.GreaterThan(0));
			
			// Verify some specific buttons from the real file
			var button10m = board.Buttons.FirstOrDefault(b => b.Name == "10 metros");
			Assert.That(button10m, Is.Not.Null);
			Assert.That(button10m.Kind, Is.EqualTo(ButtonKind.Analysis));
			Assert.That(button10m.LeadMs, Is.EqualTo(2000));
			Assert.That(button10m.LagMs, Is.EqualTo(5000));
		}

		[Test]
		public void Import_Real_Futsal_Team_Ltt()
		{
			string path = GetFixturePath("FUTSAL.ltt");
			if (!File.Exists(path)) Assert.Ignore("Fixture FUTSAL.ltt not found");

			var team = LegacyJsonImporter.ImportTeam(path);

			Assert.That(team, Is.Not.Null);
			// The file had ID: 0000... and empty List in the preview, let's see if it has data
			Assert.That(team.Players, Is.Not.Null);
		}
	}
}
