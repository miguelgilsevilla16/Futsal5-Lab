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
using LongoMatch.Core.Common;
using LongoMatch.Core.Store.Templates;
using LongoMatch.DB;
using LongoMatch.Services;
using LongoMatch.Services.Services;
using Moq;
using LongoMatch.Core.Interfaces.GUI;
using NUnit.Framework;

namespace Tests.Services
{
	[TestFixture]
	public class TestPathSafety
	{
		string tmp;

		[SetUp]
		public void SetUp ()
		{
			tmp = Path.Combine (Path.GetTempPath (), "am-" + Guid.NewGuid ());
			Directory.CreateDirectory (tmp);
		}

		[TearDown]
		public void TearDown ()
		{
			Directory.Delete (tmp, true);
		}

		[TestCase ("Fútbol 7")]
		[TestCase ("Equipo A.v2")]
		[TestCase ("Balonmano-sub16_2026")]
		public void AcceptsNormalNames (string name)
		{
			Assert.IsTrue (SafePaths.IsSafeFileName (name));
			string p = SafePaths.Combine (tmp, name, ".lct");
			Assert.AreEqual (Path.GetFullPath (tmp), Path.GetDirectoryName (p));
		}

		[TestCase ("..")]
		[TestCase ("../evil")]
		[TestCase ("..\\evil")]
		[TestCase ("sub/dir")]
		[TestCase ("C:evil")]
		[TestCase ("/etc/passwd")]
		[TestCase ("CON")]
		[TestCase ("nul.txt")]
		[TestCase ("trailing.")]
		[TestCase ("trailing ")]
		[TestCase ("")]
		[TestCase ("   ")]
		[TestCase ("a\0b")]
		public void RejectsDangerousNames (string name)
		{
			Assert.IsFalse (SafePaths.IsSafeFileName (name));
			Assert.Throws<ArgumentException> (() => SafePaths.Combine (tmp, name, ".lct"));
		}

		[Test]
		public void StorageCannotWriteOutsideItsFolder ()
		{
			string storeDir = Path.Combine (tmp, "store");
			FileStorage fs = new FileStorage (storeDir);
			Dashboard d = Dashboard.DefaultTemplate (1);
			d.Name = Path.Combine ("..", "..", "pwned");
			Assert.Throws<ArgumentException> (() => fs.Store (d));
			Assert.IsEmpty (Directory.GetFiles (tmp, "pwned*", SearchOption.AllDirectories));
		}

		[Test]
		public void StorageCannotDeleteOutsideItsFolder ()
		{
			string victim = Path.Combine (tmp, "victim.lct");
			File.WriteAllText (victim, "keep me");
			FileStorage fs = new FileStorage (Path.Combine (tmp, "store"));
			Dashboard d = Dashboard.DefaultTemplate (1);
			d.Name = Path.Combine ("..", "..", "victim");
			fs.Delete (d); // errors are logged, never propagated, as in the original
			Assert.IsTrue (File.Exists (victim));
		}

		[Test]
		public void StorageStillWorksWithNormalNames ()
		{
			FileStorage fs = new FileStorage (Path.Combine (tmp, "store"));
			Dashboard d = Dashboard.DefaultTemplate (1);
			d.Name = "Fútbol sala";
			fs.Store (d);
			var found = fs.Retrieve<Dashboard> (new Dictionary<string, object> { { "Name", "Fútbol sala" } });
			Assert.AreEqual (1, found.Count);
			Assert.IsEmpty (fs.Retrieve<Dashboard> (new Dictionary<string, object> { { "Name", "../Fútbol sala" } }));
			fs.Delete (d);
			Assert.IsEmpty (fs.RetrieveAll<Dashboard> ());
		}

		[Test]
		public void DatabaseNamesAreValidated ()
		{
			var gui = new Mock<IGUIToolkit> ();
			string dbDir = Path.Combine (tmp, "db");
			Directory.CreateDirectory (dbDir);
			DataBaseManager dbm = new DataBaseManager (dbDir, gui.Object);
			dbm.UpdateDatabases ();
			Assert.Throws<ArgumentException> (() => dbm.Add (Path.Combine ("..", "escape")));
			Assert.IsFalse (Directory.Exists (Path.Combine (tmp, "escape.ldb")));
			Assert.IsNotNull (dbm.Add ("Temporada 2026"));
			Assert.IsTrue (Directory.Exists (Path.Combine (dbDir, "Temporada 2026.ldb")));
		}
	}
}
