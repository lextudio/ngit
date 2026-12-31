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

/// <summary>
/// Utility for writing reflog entries using the traditional one-file-per-log
/// format.
/// </summary>
public class ReflogWriter {
	/// <summary>Get the ref name to be used for when locking a ref's log for rewriting.</summary>
	/// <param name="name">
	/// name of the ref, relative to the Git repository top level
	///            directory (so typically starts with refs/).
	/// </param>
	/// <returns>the name of the ref's lock ref.</returns>
	public static string RefLockFor(string name) {
		return name + Constants.LOCK_SUFFIX;
	}

	private readonly RefDirectory refdb;

	private readonly bool forceWrite;

	/// <summary>Create writer for ref directory.</summary>
	/// <param name="refdb">
	/// a <see cref="RefDirectory"/>
	///            object.
	/// </param>
	public ReflogWriter(RefDirectory refdb) : this(refdb, false) {
	}

	/// <summary>Create writer for ref directory.</summary>
	/// <param name="refdb">
	/// a <see cref="RefDirectory"/>
	///            object.
	/// </param>
	/// <param name="forceWrite">
	/// true to write to disk all entries logged, false to respect the
	///            repository's config and current log file status.
	/// </param>
	public ReflogWriter(RefDirectory refdb, bool forceWrite) {
		this.refdb = refdb;
		this.forceWrite = forceWrite;
	}

	/// <summary>Create the log directories.</summary>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <returns>this writer.</returns>
	public virtual ReflogWriter Create() {
		FileUtils.Mkdir(refdb.logsDir);
		FileUtils.Mkdir(refdb.logsRefsDir);
		FileUtils.Mkdir(new File(refdb.logsRefsDir, Constants.R_HEADS.Substring(Constants.R_REFS.Length)));
		return this;
	}

	/// <summary>Write the given entry to the ref's log.</summary>
	/// <param name="refName">a <c>java.lang.String</c> object.</param>
	/// <param name="entry">a <see cref="ReflogEntry"/> object.</param>
	/// <returns>this writer</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual ReflogWriter Log(string refName, ReflogEntry entry) {
		return Log(refName, entry.OldId, entry.NewId, entry.Who, entry.Comment);
	}

	/// <summary>Write the given entry information to the ref's log</summary>
	/// <param name="refName">ref name</param>
	/// <param name="oldId">old object id</param>
	/// <param name="newId">new object id</param>
	/// <param name="ident">a <see cref="PersonIdent"/></param>
	/// <param name="message">reflog message</param>
	/// <returns>this writer</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual ReflogWriter Log(string refName, ObjectId oldId, ObjectId newId, PersonIdent ident, string message) {
		byte[] encoded = Encode(oldId, newId, ident, message);
		return Log(refName, encoded);
	}

	/// <summary>Write the given ref update to the ref's log.</summary>
	/// <param name="update">a <see cref="RefUpdate"/></param>
	/// <param name="msg">reflog message</param>
	/// <param name="deref">whether to dereference symbolic refs</param>
	/// <returns>this writer</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual ReflogWriter Log(RefUpdate update, string msg, bool deref) {
		ObjectId oldId = update.OldObjectId;
		ObjectId newId = update.NewObjectId;
		Ref @ref = update.Ref;
		PersonIdent ident = update.RefLogIdent;
		if (ident == null) {
			ident = new PersonIdent(refdb.Repository);
		}
		else {
			ident = new PersonIdent(ident);
		}
		byte[] rec = Encode(oldId, newId, ident, msg);
		if (deref && @ref.IsSymbolic) {
			Log(@ref.Name, rec);
			Log(@ref.Leaf.Name, rec);
		}
		else {
			Log(@ref.Name, rec);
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
		WriteConfig wc = refdb.Repository.GetConfig().Get<WriteConfig>(WriteConfig.KEY);
		using (FileOutputStream @out = GetFileOutputStream(log))
		{
			if (wc.FSyncRefFiles) {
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
		Repository repo = refdb.Repository;
		CoreConfig.LogRefUpdates value = repo.IsBare ? CoreConfig.LogRefUpdates.FALSE : CoreConfig.LogRefUpdates.TRUE;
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
