/*
 * Copyright (C) 2009, Constantine Plotnikov <constantine.plotnikov@gmail.com>
 * Copyright (C) 2007, Dave Watson <dwatson@mimvista.com>
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2009, JetBrains s.r.o.
 * Copyright (C) 2008-2009, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2008, 2023 Thad Hughes <thadh@thad.corp.google.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Storage.File;

using Sharpen;
using Config = NGit.Config;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using Constants = NGit.Constants;
using FS = NGit.Util.FS;
using FileSnapshot = NGit.Internal.Storage.File.FileSnapshot;
using FileUtils = NGit.Util.FileUtils;
using IO = NGit.Util.IO;
using JGitText = NGit.Internal.JGitText;
using LockFailedException = NGit.Errors.LockFailedException;
using LockFile = NGit.Internal.Storage.File.LockFile;
using ObjectId = NGit.ObjectId;
using RawParseUtils = NGit.Util.RawParseUtils;
using StoredConfig = NGit.StoredConfig;

/*
 * The configuration file that is stored in the file of the file system.
 */
public class FileBasedConfig : StoredConfig {
	private readonly global::Sharpen.File configFile;

	private readonly FS fs;

	// In-process synchronization between load() and save().
	private readonly ReentrantReadWriteLock @lock;

	private bool utf8Bom;

	private volatile FileSnapshot snapshot;

	private volatile ObjectId hash;

	private AtomicBoolean exists = new AtomicBoolean();

	/*
	 * Create a configuration with no default fallback.
	 *
	 * @param cfgLocation
	 *            the location of the configuration file on the file system
	 * @param fs
	 *            the file system abstraction which will be necessary to perform
	 *            certain file system operations.
	 */
	public FileBasedConfig(global::Sharpen.File cfgLocation, FS fs) : this(null, cfgLocation, fs) {
	}

	/*
	 * The constructor
	 *
	 * @param base
	 *            the base configuration file
	 * @param cfgLocation
	 *            the location of the configuration file on the file system
	 * @param fs
	 *            the file system abstraction which will be necessary to perform
	 *            certain file system operations.
	 */
	public FileBasedConfig(Config @base, global::Sharpen.File cfgLocation, FS fs) : base(@base) {
		configFile = cfgLocation;
		this.fs = fs;
		this.snapshot = FileSnapshot.DIRTY;
		this.hash = ObjectId.ZeroId();
		this.@lock = new ReentrantReadWriteLock(false);
	}

	protected internal override bool NotifyUponTransientChanges() {
		// we will notify listeners upon save()
		return false;
	}

	/*
	 * Get location of the configuration file on disk
	 *
	 * @return location of the configuration file on disk
	 */
	public global::Sharpen.File File => configFile;

	internal virtual bool Exists() {
		return exists.Get();
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Load the configuration as a Git text style configuration file.
	 * <p>
	 * If the file does not exist, this configuration is cleared, and thus
	 * behaves the same as though the file exists, but is empty.
	 */
	public override void Load() {
		@lock.ReadLock().Lock();
		try {
			bool? wasRead = FileUtils.ReadWithRetries<bool?>(File, new FileUtils.IOFunctionLambda<global::Sharpen.File, bool?>((a0_) => this.Load(a0_)));
			if (wasRead == null) {
				Clear();
				snapshot = FileSnapshot.MISSING_FILE;
			}
			exists.Set(wasRead != null);
		}
		catch (System.IO.IOException e) {
			throw e;
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			throw new ConfigInvalidException(MessageFormat.Format(JGitText.Get().cannotReadFile, File), e);
		}
		finally {
			@lock.ReadLock().Unlock();
		}
	}

	private bool? Load(global::Sharpen.File f) {
		FileSnapshot oldSnapshot = snapshot;
		// don't use config in this snapshot to avoid endless recursion
		FileSnapshot newSnapshot = FileSnapshot.SaveNoConfig(f);
		byte[] @in = IO.ReadFully(f);
		ObjectId newHash = Hash(@in);
		if (hash.Equals(newHash)) {
			if (oldSnapshot.Equals(newSnapshot)) {
				oldSnapshot.SetClean(newSnapshot);
			}
			else {
				snapshot = newSnapshot;
			}
		}
		else {
			string decoded;
			if (IsUtf8(@in)) {
				decoded = RawParseUtils.Decode(StandardCharsets.UTF_8, @in, 3, @in.Length);
				utf8Bom = true;
			}
			else {
				decoded = RawParseUtils.Decode(@in);
			}
			FromText(decoded);
			snapshot = newSnapshot;
			hash = newHash;
		}
		return Boolean.TRUE;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Save the configuration as a Git text style configuration file.
	 * <p>
	 * <b>Warning:</b> Although this method uses the traditional Git file
	 * locking approach to protect against concurrent writes of the
	 * configuration file, it does not ensure that the file has not been
	 * modified since the last read, which means updates performed by other
	 * objects accessing the same backing file may be lost.
	 */
	public override void Save() {
		@lock.WriteLock().Lock();
		try {
			byte[] @out;
			string text = ToText();
			if (utf8Bom) {
				ByteArrayOutputStream bos = new ByteArrayOutputStream();
				bos.Write(0xEF);
				bos.Write(0xBB);
				bos.Write(0xBF);
				bos.Write(text.GetBytes(StandardCharsets.UTF_8));
				@out = bos.ToByteArray();
			}
			else {
				@out = Constants.Encode(text);
			}
			LockFile lf = new LockFile(File);
			try {
				if (!lf.Lock()) {
					throw new LockFailedException(File);
				}
				lf.SetNeedSnapshotNoConfig(true);
				lf.Write(@out);
				if (!lf.Commit()) {
					throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotCommitWriteTo, File));
				}
			}
			finally {
				lf.Unlock();
			}
			snapshot = lf.CommitSnapshot;
			hash = Hash(@out);
			exists.Set(true);
		}
		finally {
			@lock.WriteLock().Unlock();
		}
		// notify the listeners
		FireConfigChangedEvent();
	}

	public override void Clear() {
		hash = Hash(new byte[0]);
		base.Clear();
	}

	private static ObjectId Hash(byte[] rawText) {
		return ObjectId.FromRaw(Constants.NewMessageDigest().Digest(rawText));
	}

	public override string ToString() {
		return this.GetType().GetSimpleName() + "[" + File.GetPath() + "]";
	}

	/*
	 * Whether the currently loaded configuration file is outdated
	 *
	 * @return returns true if the currently loaded configuration file is older
	 *         than the file on disk
	 */
	public virtual bool IsOutdated => snapshot.IsModified(File);

	/*
	 * {@inheritDoc}
	 *
	 * @since 4.10
	 */
	protected internal override byte[] ReadIncludedConfig(string relPath) {
		global::Sharpen.File file;
		if (relPath.StartsWithOrdinal("~/")) {
			//$NON-NLS-1$
			file = fs.Resolve(fs.UserHome(), relPath.Substring(2));
		}
		else {
			file = fs.Resolve(configFile.GetParentFile(), relPath);
		}
		if (!file.Exists()) {
			return null;
		}
		try {
			return IO.ReadFully(file);
		}
		catch (System.IO.FileNotFoundException e) {
			return null;
		}
		catch (System.IO.IOException ioe) {
			throw new ConfigInvalidException(MessageFormat.Format(JGitText.Get().cannotReadFile, relPath), ioe);
		}
	}
}
