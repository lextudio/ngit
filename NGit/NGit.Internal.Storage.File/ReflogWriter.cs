/*
 * Copyright (C) 2007, Dave Watson <dwatson@mimvista.com>
 * Copyright (C) 2009-2010, Google Inc.
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using CoreConfig = NGit.CoreConfig;
using FileUtils = NGit.Util.FileUtils;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using PersonIdent = NGit.PersonIdent;
using Ref = NGit.Ref;
using RefUpdate = NGit.RefUpdate;
using ReflogEntry = NGit.ReflogEntry;
using Repository = NGit.Repository;

/*
 * Utility for writing reflog entries using the traditional one-file-per-log
 * format.
 */
public class ReflogWriter {
	/*
	 * Get the ref name to be used for when locking a ref's log for rewriting.
	 *
	 * @param name
	 *            name of the ref, relative to the Git repository top level
	 *            directory (so typically starts with refs/).
	 * @return the name of the ref's lock ref.
	 */
	public static string RefLockFor(string name) {
		return name + Constants.LOCK_SUFFIX;
	}

	private readonly RefDirectory refdb;

	private readonly bool forceWrite;

	/*
	 * Create writer for ref directory.
	 *
	 * @param refdb
	 *            a {@link org.eclipse.jgit.internal.storage.file.RefDirectory}
	 *            object.
	 */
	public ReflogWriter(RefDirectory refdb) : this(refdb, false) {
	}

	/*
	 * Create writer for ref directory.
	 *
	 * @param refdb
	 *            a {@link org.eclipse.jgit.internal.storage.file.RefDirectory}
	 *            object.
	 * @param forceWrite
	 *            true to write to disk all entries logged, false to respect the
	 *            repository's config and current log file status.
	 */
	public ReflogWriter(RefDirectory refdb, bool forceWrite) {
		this.refdb = refdb;
		this.forceWrite = forceWrite;
	}

	/*
	 * Create the log directories.
	 *
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @return this writer.
	 */
	public virtual ReflogWriter Create() {
		FileUtils.Mkdir(refdb.logsDir);
		FileUtils.Mkdir(refdb.logsRefsDir);
		FileUtils.Mkdir(new File(refdb.logsRefsDir, Constants.R_HEADS.Substring(Constants.R_REFS.Length)));
		return this;
	}

	/*
	 * Write the given entry to the ref's log.
	 *
	 * @param refName
	 *            a {@link java.lang.String} object.
	 * @param entry
	 *            a {@link org.eclipse.jgit.lib.ReflogEntry} object.
	 * @return this writer
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual ReflogWriter Log(string refName, ReflogEntry entry) {
		return Log(refName, entry.GetOldId(), entry.GetNewId(), entry.GetWho(), entry.GetComment());
	}

	/*
	 * Write the given entry information to the ref's log
	 *
	 * @param refName
	 *            ref name
	 * @param oldId
	 *            old object id
	 * @param newId
	 *            new object id
	 * @param ident
	 *            a {@link org.eclipse.jgit.lib.PersonIdent}
	 * @param message
	 *            reflog message
	 * @return this writer
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual ReflogWriter Log(string refName, ObjectId oldId, ObjectId newId, PersonIdent ident, string message) {
		byte[] encoded = Encode(oldId, newId, ident, message);
		return Log(refName, encoded);
	}

	/*
	 * Write the given ref update to the ref's log.
	 *
	 * @param update
	 *            a {@link org.eclipse.jgit.lib.RefUpdate}
	 * @param msg
	 *            reflog message
	 * @param deref
	 *            whether to dereference symbolic refs
	 * @return this writer
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual ReflogWriter Log(RefUpdate update, string msg, bool deref) {
		ObjectId oldId = update.GetOldObjectId();
		ObjectId newId = update.GetNewObjectId();
		Ref @ref = update.GetRef();
		PersonIdent ident = update.GetRefLogIdent();
		if (ident == null) {
			ident = new PersonIdent(refdb.GetRepository());
		}
		else {
			ident = new PersonIdent(ident);
		}
		byte[] rec = Encode(oldId, newId, ident, msg);
		if (deref && @ref.IsSymbolic()) {
			Log(@ref.GetName(), rec);
			Log(@ref.GetLeaf().GetName(), rec);
		}
		else {
			Log(@ref.GetName(), rec);
		}
		return this;
	}

	private byte[] Encode(ObjectId oldId, ObjectId newId, PersonIdent ident, string message) {
		StringBuilder r = new StringBuilder();
		r.Append(ObjectId.ToString(oldId));
		r.Append(' ');
		r.Append(ObjectId.ToString(newId));
		r.Append(' ');
		AppendSanitizedIdent(r, ident.ToExternalString());
		r.Append('\t');
		AppendSanitizedMessage(r, message);
		r.Append('\n');
		return Constants.Encode(r.ToString());
	}

	private static void AppendSanitizedIdent(StringBuilder r, string ident) {
		int len = ident.Length;
		for (int i = 0; i < len; i++) {
			char c = ident[i];
			if (c != '\r' && c != '\n' && c != '\u0000') {
				r.Append(c);
			}
		}
	}

	private static void AppendSanitizedMessage(StringBuilder r, string message) {
		int len = message.Length;
		for (int i = 0; i < len; i++) {
			char c = message[i];
			if (c == '\r') {
				r.Append(' ');
				if (i + 1 < len && message[i + 1] == '\n') {
					i++;
				}
			}
			else if (c == '\n') {
				r.Append(' ');
			}
			else if (c != '\u0000') {
				r.Append(c);
			}
		}
	}

	private FileOutputStream GetFileOutputStream(File log) {
		try {
			return new FileOutputStream(log, true);
		}
		catch (System.IO.FileNotFoundException err) {
			File dir = log.GetParentFile();
			if (dir.Exists()) {
				throw err;
			}
			if (!dir.Mkdirs() && !dir.IsDirectory()) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotCreateDirectory, dir));
			}
			return new FileOutputStream(log, true);
		}
	}

	private ReflogWriter Log(string refName, byte[] rec) {
		File log = refdb.LogFor(refName);
		bool write = forceWrite || ShouldAutoCreateLog(refName) || log.IsFile();
		if (!write) {
			return this;
		}
		WriteConfig wc = refdb.GetRepository().GetConfig().Get<WriteConfig>(WriteConfig.KEY);
		using (FileOutputStream @out = GetFileOutputStream(log))
		{
			if (wc.GetFSyncRefFiles()) {
				FileChannel fc = @out.GetChannel();
				ByteBuffer buf = ByteBuffer.Wrap(rec);
				while (0 < buf.Remaining()) {
					fc.Write(buf);
				}
				fc.Force(true);
			}
			else {
				@out.Write(rec);
			}
		}
		return this;
	}

	private bool ShouldAutoCreateLog(string refName) {
		Repository repo = refdb.GetRepository();
		CoreConfig.LogRefUpdates value = repo.IsBare() ? CoreConfig.LogRefUpdates.FALSE : CoreConfig.LogRefUpdates.TRUE;
		value = repo.GetConfig().GetEnum<CoreConfig.LogRefUpdates>(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_LOGALLREFUPDATES, value);
		if (value != null) {
			switch (value.Ordinal()) {
			case 0 /* FALSE */:
				break;
			case 1 /* TRUE */:
				return refName.Equals(Constants.HEAD) || refName.StartsWithOrdinal(Constants.R_HEADS) || refName.StartsWithOrdinal(Constants.R_REMOTES) || refName.StartsWithOrdinal(Constants.R_NOTES);
			case 2 /* ALWAYS */:
				return refName.Equals(Constants.HEAD) || refName.StartsWithOrdinal(Constants.R_REFS);
			default:
				break;
			}
		}
		return false;
	}
}
