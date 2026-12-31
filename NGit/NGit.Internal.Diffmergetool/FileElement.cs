/*
 * Copyright (C) 2018-2021, Andre Bossert <andre.bossert@siemens.com>
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Diffmergetool;

using Sharpen;
using DiffEntry = NGit.Diff.DiffEntry;

/// <summary>The element used as left or right file for compare.</summary>
public class FileElement {
	/// <summary>The file element type.</summary>
	public class Type : Sharpen.Enum {
		/// <summary>The local file element (ours).</summary>
		[Sharpen.JavaName("LOCAL")] public static readonly Type Local = (Type)new Type().Init("LOCAL", 0);

		/// <summary>The remote file element (theirs).</summary>
		[Sharpen.JavaName("REMOTE")] public static readonly Type Remote = (Type)new Type().Init("REMOTE", 1);

		/// <summary>The merged file element (path in worktree).</summary>
		[Sharpen.JavaName("MERGED")] public static readonly Type Merged = (Type)new Type().Init("MERGED", 2);

		/// <summary>The base file element (of ours and theirs).</summary>
		[Sharpen.JavaName("BASE")] public static readonly Type Base = (Type)new Type().Init("BASE", 3);

		/// <summary>The backup file element (copy of merged / conflicted).</summary>
		[Sharpen.JavaName("BACKUP")] public static readonly Type Backup = (Type)new Type().Init("BACKUP", 4);

		private static readonly Type[] values_ = { Local, Remote, Merged, Base, Backup };

		public static Type[] Values() {
			return (Type[])values_.Clone();
		}

		public static Type ValueOf(string name) {
			return (Type)Sharpen.Enum.ValueOf(typeof(Type), name);
		}
	}

	private readonly string path;

	private readonly FileElement.Type type;

	private readonly global::Sharpen.File workDir;

	private InputStream stream;

	private global::Sharpen.File tempFile;

	/// <summary>Creates file element for path.</summary>
	/// <param name="path">the file path</param>
	/// <param name="type">the element type</param>
	public FileElement(string path, FileElement.Type type) : this(path, type, null) {
	}

	/// <summary>Creates file element for path.</summary>
	/// <param name="path">the file path</param>
	/// <param name="type">the element type</param>
	/// <param name="workDir">
	/// the working directory of the path (can be null, then current
	///            working dir is used)
	/// </param>
	public FileElement(string path, FileElement.Type type, global::Sharpen.File workDir) : this(path, type, workDir, null) {
	}

	/// <summary>Create file element</summary>
	/// <param name="path">the file path</param>
	/// <param name="type">the element type</param>
	/// <param name="workDir">
	/// the working directory of the path (can be null, then current
	///            working dir is used)
	/// </param>
	/// <param name="stream">
	/// the object stream to load and write on demand, @see getFile(),
	///            to tempFile once (can be null)
	/// </param>
	public FileElement(string path, FileElement.Type type, global::Sharpen.File workDir, InputStream stream) {
		this.path = path;
		this.type = type;
		this.workDir = workDir;
		this.stream = stream;
	}

	/// <summary>Get path</summary>
	/// <value>the file path</value>
	public virtual string Path => path;

	/// <summary>Get type</summary>
	/// <returns>the element type</returns>
	public virtual FileElement.Type GetType() {
		return type;
	}

	/// <summary>Get file</summary>
	/// <value>the object stream</value>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// <para>
	/// Return
	/// </para><list type="bullet">
	/// <item><description>a temporary file if already created and stream is not valid</description></item>
	/// <item><description>OR a real file from work tree: if no temp file was created (@see
	/// createTempFile()) and if no stream was set</description></item>
	/// <item><description>OR an empty temporary file if path is "/dev/null"</description></item>
	/// <item><description>OR a temporary file with stream content if stream is valid (not
	/// null); stream is closed and invalidated (set to null) after write to temp
	/// file, so stream is used only once during first call!</description></item>
	/// </list>
	/// </remarks>
	public virtual global::Sharpen.File File {
		get {
			// if we have already temp file and no stream
			// then just return this temp file (it was filled from outside)
			if ((tempFile != null) && (stream == null)) {
				return tempFile;
			}
			global::Sharpen.File file = new global::Sharpen.File(workDir, path);
			// if we have a stream or file is missing (path is "/dev/null")
			// then optionally create temporary file and fill it with stream content
			if ((stream != null) || IsNullPath) {
				if (tempFile == null) {
					tempFile = GetTempFile(file, type.Name(), null);
				}
				if (stream != null) {
					CopyFromStream(tempFile, stream);
				}
				// invalidate the stream, because it is used once
				stream = null;
				return tempFile;
			}
			return file;
		}
	}

	/// <summary>Check if path id "/dev/null"</summary>
	/// <value>true if path is "/dev/null"</value>
	public virtual bool IsNullPath => path.Equals(DiffEntry.DevNull);

	/// <summary>Create temporary file in given or system temporary directory.</summary>
	/// <param name="directory">
	/// the directory for the file (can be null); if null system
	///            temporary directory is used
	/// </param>
	/// <returns>temporary file in directory or in the system temporary directory</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual global::Sharpen.File CreateTempFile(global::Sharpen.File directory) {
		if (tempFile == null) {
			tempFile = GetTempFile(new global::Sharpen.File(path), type.Name(), directory);
		}
		return tempFile;
	}

	/// <summary>Delete and invalidate temporary file if necessary.</summary>
	public virtual void CleanTemporaries() {
		if (tempFile != null && tempFile.Exists()) {
			tempFile.Delete();
		}
		tempFile = null;
	}

	/// <summary>Replace variable in input.</summary>
	/// <param name="input">the input string</param>
	/// <returns>the replaced input string</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual string ReplaceVariable(string input) {
		return input.Replace("$" + type.Name(), File.GetPath());
		//$NON-NLS-1$
	}

	/// <summary>Add variable to environment map.</summary>
	/// <param name="env">the environment where this element should be added</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void AddToEnv(Map<string, string> env) {
		env.Put(type.Name(), File.GetPath());
	}

	private static global::Sharpen.File GetTempFile(global::Sharpen.File file, string midName, global::Sharpen.File workingDir) {
		string[] fileNameAndExtension = SplitBaseFileNameAndExtension(file);
		// TODO: avoid long random file name (number generated by
		// createTempFile)
		return global::Sharpen.File.CreateTempFile(fileNameAndExtension[0] + "_" + midName + "_", fileNameAndExtension[1], workingDir);
	}

	private static void CopyFromStream(global::Sharpen.File file, InputStream stream) {
		try {
			using (OutputStream outStream = new FileOutputStream(file))
			{
				int read = 0;
				byte[] bytes = new byte[8 * 1024];
				while ((read = stream.Read(bytes)) != -1) {
					outStream.Write(bytes, 0, read);
				}
			}
		}
		finally {
			// stream can only be consumed once --> close it and invalidate
			stream.Close();
		}
	}

	private static string[] SplitBaseFileNameAndExtension(global::Sharpen.File file) {
		string[] result = new string[2];
		result[0] = file.GetName();
		result[1] = "";
		//$NON-NLS-1$
		int idx = result[0].LastIndexOfOrdinal(".");
		//$NON-NLS-1$
		// if "." was found (>-1) and last-index is not first char (>0), then
		// split (same behavior like cgit)
		if (idx > 0) {
			result[1] = result[0].SubstringTo(idx, result[0].Length);
			result[0] = result[0].SubstringTo(0, idx);
		}
		return result;
	}
}
