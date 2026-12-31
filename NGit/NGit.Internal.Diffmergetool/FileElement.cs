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

/*
 * The element used as left or right file for compare.
 *
 */
public class FileElement {
	/*
	 * The file element type.
	 */
	public class Type : Sharpen.Enum {
		/*
		 * The local file element (ours).
		 */
		public static readonly Type LOCAL = (Type)new Type().Init("LOCAL", 0);

		/*
		 * The remote file element (theirs).
		 */
		public static readonly Type REMOTE = (Type)new Type().Init("REMOTE", 1);

		/*
		 * The merged file element (path in worktree).
		 */
		public static readonly Type MERGED = (Type)new Type().Init("MERGED", 2);

		/*
		 * The base file element (of ours and theirs).
		 */
		public static readonly Type BASE = (Type)new Type().Init("BASE", 3);

		/*
		 * The backup file element (copy of merged / conflicted).
		 */
		public static readonly Type BACKUP = (Type)new Type().Init("BACKUP", 4);

		private static readonly Type[] values_ = { LOCAL, REMOTE, MERGED, BASE, BACKUP };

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

	/*
	 * Creates file element for path.
	 *
	 * @param path
	 *            the file path
	 * @param type
	 *            the element type
	 */
	public FileElement(string path, FileElement.Type type) : this(path, type, null) {
	}

	/*
	 * Creates file element for path.
	 *
	 * @param path
	 *            the file path
	 * @param type
	 *            the element type
	 * @param workDir
	 *            the working directory of the path (can be null, then current
	 *            working dir is used)
	 */
	public FileElement(string path, FileElement.Type type, global::Sharpen.File workDir) : this(path, type, workDir, null) {
	}

	/*
	 * Create file element
	 *
	 * @param path
	 *            the file path
	 * @param type
	 *            the element type
	 * @param workDir
	 *            the working directory of the path (can be null, then current
	 *            working dir is used)
	 * @param stream
	 *            the object stream to load and write on demand, @see getFile(),
	 *            to tempFile once (can be null)
	 */
	public FileElement(string path, FileElement.Type type, global::Sharpen.File workDir, InputStream stream) {
		this.path = path;
		this.type = type;
		this.workDir = workDir;
		this.stream = stream;
	}

	/*
	 * Get path
	 *
	 * @return the file path
	 */
	public virtual string Path => path;

	/*
	 * Get type
	 *
	 * @return the element type
	 */
	public virtual FileElement.Type GetType() {
		return type;
	}

	/*
	 * Get file
	 * <p>
	 * Return
	 * <ul>
	 * <li>a temporary file if already created and stream is not valid</li>
	 * <li>OR a real file from work tree: if no temp file was created (@see
	 * createTempFile()) and if no stream was set</li>
	 * <li>OR an empty temporary file if path is "/dev/null"</li>
	 * <li>OR a temporary file with stream content if stream is valid (not
	 * null); stream is closed and invalidated (set to null) after write to temp
	 * file, so stream is used only once during first call!</li>
	 * </ul>
	 *
	 * @return the object stream
	 * @throws IOException
	 *             if an IO error occurred
	 */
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

	/*
	 * Check if path id "/dev/null"
	 *
	 * @return true if path is "/dev/null"
	 */
	public virtual bool IsNullPath => path.Equals(DiffEntry.DEV_NULL);

	/*
	 * Create temporary file in given or system temporary directory.
	 *
	 * @param directory
	 *            the directory for the file (can be null); if null system
	 *            temporary directory is used
	 * @return temporary file in directory or in the system temporary directory
	 * @throws IOException
	 *             if an IO error occurred
	 */
	public virtual global::Sharpen.File CreateTempFile(global::Sharpen.File directory) {
		if (tempFile == null) {
			tempFile = GetTempFile(new global::Sharpen.File(path), type.Name(), directory);
		}
		return tempFile;
	}

	/*
	 * Delete and invalidate temporary file if necessary.
	 */
	public virtual void CleanTemporaries() {
		if (tempFile != null && tempFile.Exists()) {
			tempFile.Delete();
		}
		tempFile = null;
	}

	/*
	 * Replace variable in input.
	 *
	 * @param input
	 *            the input string
	 * @return the replaced input string
	 * @throws IOException
	 *             if an IO error occurred
	 */
	public virtual string ReplaceVariable(string input) {
		return input.Replace("$" + type.Name(), File.GetPath());
		//$NON-NLS-1$
	}

	/*
	 * Add variable to environment map.
	 *
	 * @param env
	 *            the environment where this element should be added
	 * @throws IOException
	 *             if an IO error occurred
	 */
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
