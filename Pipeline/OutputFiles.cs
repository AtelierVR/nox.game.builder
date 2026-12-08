using System;
using System.IO;
using Nox.CCK.Mods;
using Nox.CCK.Utils;
using Nox.ModLoader.Typing;
using Logger = Nox.CCK.Utils.Logger;

namespace Nox.GameBuilder.Pipeline {
	/// <summary>
	/// Files written next to the player, outside of the folders Unity fills itself: the host
	/// configuration of a WebGL build and whatever the mods declare in the <c>output</c> section of
	/// their <c>nox.mod.json</c>.
	/// </summary>
	public static class OutputFiles {
		private const string WebGLHostConfig = "nginx.conf";

		/// <summary>
		/// Writes the static host configuration of a WebGL build. A module is loaded from a URL, so the
		/// player has to be served by a web server: the configuration is shipped with the build so the
		/// deployment only has to mount the output folder.
		/// </summary>
		public static void WriteWebGLHost(string outputPath) {
			var template = BuildTemplates.Get("webgl/" + WebGLHostConfig);
			if (template == null) {
				Logger.LogWarning($"WebGL host template '{WebGLHostConfig}' is missing from the builder package.");
				return;
			}

			var destination = Path.Combine(outputPath, WebGLHostConfig);
			File.Copy(template, destination, true);
			Logger.Log($"WebGL host configuration written: {destination}");
		}

		/// <summary>
		/// Moves everything Unity writes inside the player folder (<c>index.html</c>, <c>Build</c>,
		/// <c>StreamingAssets</c>, <c>TemplateData</c>) up to the build root and removes the player folder,
		/// so the server serves the page as the site index and the game data (<c>Nox/game_data.json</c>,
		/// resolved against the page URL) sits next to it. The relative URLs stay valid.
		/// </summary>
		public static void FlattenWebGLPlayer(string outputPath, string buildName) {
			var playerFolder = Path.Combine(outputPath, buildName.TrimEnd('/', '\\'));

			if (!Directory.Exists(playerFolder)) {
				Logger.LogWarning($"WebGL player folder not found: {playerFolder}");
				return;
			}

			foreach (var entry in Directory.GetFileSystemEntries(playerFolder)) {
				var destination = Path.Combine(outputPath, Path.GetFileName(entry));

				if (string.Equals(
					Path.GetFullPath(destination).TrimEnd(Path.DirectorySeparatorChar),
					Path.GetFullPath(playerFolder).TrimEnd(Path.DirectorySeparatorChar),
					StringComparison.OrdinalIgnoreCase)) {
					Logger.LogWarning($"Skipping '{entry}': it resolves to the player folder itself.");
					continue;
				}

				if (Directory.Exists(entry)) {
					if (Directory.Exists(destination))
						Directory.Delete(destination, true);

					Directory.Move(entry, destination);
					continue;
				}

				File.Copy(entry, destination, true);
				File.Delete(entry);
			}

			if (IsEmptyDirectory(playerFolder))
				Directory.Delete(playerFolder);
			else
				Logger.LogWarning($"WebGL player folder is not empty: {playerFolder}");

			Logger.Log($"WebGL player merged into: {outputPath}");
		}

		private static bool IsEmptyDirectory(string path)
			=> Directory.GetFileSystemEntries(path).Length == 0;

		/// <summary>
		/// Copies the files the mods declare in their <c>output</c> section, keeping the ones the
		/// player reached already (a mod writing the same path overrides it on purpose).
		/// </summary>
		public static void Copy(IMod[] mods, Platform target, string outputPath) {
			if (mods is not { Length: > 0 })
				return;

			var root = Path.GetFullPath(outputPath);

			foreach (var mod in mods) {
				var folder = mod.GetData<string>("folder");
				if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
					continue;

				foreach (var entry in mod.Metadata.GetOutput()) {
					if (!entry.IsCompatible(target, target.DefaultArchitecture())) {
						Logger.LogDebug($"Skipping output '{entry}' of {mod.Metadata.Id}: not for {target.GetPlatformName()}.");
						continue;
					}

					try {
						CopyEntry(mod.Metadata.Id, Path.GetFullPath(folder), root, entry);
					} catch (Exception e) {
						Logger.LogWarning($"Failed to write output '{entry}' of {mod.Metadata.Id}: {e.Message}");
					}
				}
			}
		}

		private static void CopyEntry(string id, string modFolder, string root, ModOutput entry) {
			var source      = Path.GetFullPath(Path.Combine(modFolder, entry.From));
			var destination = Path.GetFullPath(Path.Combine(root, entry.To));

			if (!IsInside(modFolder, source) || !IsInside(root, destination)) {
				Logger.LogWarning($"Output '{entry}' of {id} leaves its folder: skipped.");
				return;
			}

			if (File.Exists(source)) {
				Directory.CreateDirectory(Path.GetDirectoryName(destination) ?? root);
				File.Copy(source, destination, true);
				Logger.Log($"Output {id}: {entry}");
				return;
			}

			if (!Directory.Exists(source)) {
				Logger.LogWarning($"Output '{entry}' of {id}: '{entry.From}' not found in {modFolder}.");
				return;
			}

			foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories)) {
				if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
					continue;

				var target = Path.Combine(destination, Path.GetRelativePath(source, file));
				Directory.CreateDirectory(Path.GetDirectoryName(target) ?? root);
				File.Copy(file, target, true);
			}

			Logger.Log($"Output {id}: {entry}");
		}

		private static bool IsInside(string folder, string path) {
			var root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

			return path.Equals(root, StringComparison.OrdinalIgnoreCase)
				|| path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
		}
	}
}
