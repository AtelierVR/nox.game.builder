using System.IO;
using UnityEditor.PackageManager;

namespace Nox.GameBuilder.Pipeline {
	/// <summary>
	/// Locates the files shipped with the builder package (deployment templates, host configuration)
	/// whatever the package source is: embedded, local or in the package cache.
	/// </summary>
	internal static class BuildTemplates {
		private const string PackageName = "nox.game.builder";

		internal static string Get(string name) {
			var root = PackageRoot();
			if (root == null)
				return null;

			var path = Path.Combine(root, "Pipeline", "Templates", name);
			return File.Exists(path) ? path : null;
		}

		private static string PackageRoot() {
			var resolved = PackageInfo.FindForAssembly(typeof(BuildTemplates).Assembly)?.resolvedPath;
			if (string.IsNullOrEmpty(resolved))
				resolved = Path.GetFullPath(Path.Combine("Packages", PackageName));

			return Directory.Exists(resolved) ? resolved : null;
		}
	}
}
