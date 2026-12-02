using System;
using System.IO;

namespace OpenSekai.Shared.Storage
{
	/// <summary>Writes a file through a temporary sibling, so a crash mid-write never leaves half a file.</summary>
	public static class AtomicFile
	{
		public static void WriteAllText(string path, string text, bool durable = false)
		{
			Write(path, temporary => File.WriteAllText(temporary, text), durable);
		}

		/// <param name="durable">
		/// Also flushes the new contents to storage before the rename, so a power loss right after
		/// cannot leave the name pointing at an empty or cut-off file. Costs a disk sync; use it for
		/// files whose loss is not recoverable, not for settings saved on every change.
		/// </param>
		public static void Write(string path, Action<string> writeTemporary, bool durable = false)
		{
			string directory = Path.GetDirectoryName(path);
			if (!string.IsNullOrEmpty(directory))
			{
				Directory.CreateDirectory(directory);
			}

			string tempPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
			try
			{
				writeTemporary(tempPath);
				if (durable)
				{
					Sync(tempPath);
				}
				if (File.Exists(path))
				{
					File.Replace(tempPath, path, null);
				}
				else
				{
					File.Move(tempPath, path);
				}
			}
			finally
			{
				if (File.Exists(tempPath))
				{
					File.Delete(tempPath);
				}
			}
		}

		/// <summary>Flushes a written file's contents from the OS cache to storage (fsync).</summary>
		public static void Sync(string path)
		{
			using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
			stream.Flush(true);
		}
	}
}
