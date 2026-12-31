/*
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2009, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using Config = NGit.Config;
using Constants = NGit.Constants;
using FileUtils = NGit.Util.FileUtils;
using IO = NGit.Util.IO;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectReader = NGit.ObjectReader;
using ObjectWritingException = NGit.Errors.ObjectWritingException;
using PackParser = NGit.Transport.PackParser;
using SHA1 = NGit.Util.Sha1.SHA1;

/// <summary>Creates loose objects in a <see cref="ObjectDirectory"/>.</summary>
public class ObjectDirectoryInserter : ObjectInserter {
	private readonly FileObjectDatabase db;

	private readonly WriteConfig config;

	private Deflater deflate;

	internal ObjectDirectoryInserter(FileObjectDatabase dest, Config cfg) {
		db = dest;
		config = cfg.Get<WriteConfig>(WriteConfig.KEY);
	}

	public override ObjectId Insert(int type, byte[] data, int off, int len) {
		return Insert(type, data, off, len, false);
	}

	/// <summary>
	/// Insert a loose object into the database. If createDuplicate is true,
	/// write the loose object even if we already have it in the loose or packed
	/// ODB.
	/// </summary>
	/// <param name="type">object type</param>
	/// <param name="data">object data</param>
	/// <param name="off">first position within @{code data}</param>
	/// <param name="len">length number of bytes to copy</param>
	/// <param name="createDuplicate">
	/// whether to insert a duplicate if an object with this id
	///            already exists
	/// </param>
	/// <returns>ObjectId the name of the object</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private ObjectId Insert(int type, byte[] data, int off, int len, bool createDuplicate) {
		ObjectId id = IdFor(type, data, off, len);
		if (!createDuplicate && db.Has(id)) {
			return id;
		}
		File tmp = ToTemp(type, data, off, len);
		return InsertOneObject(tmp, id, createDuplicate);
	}

	public override ObjectId Insert(int type, long len, InputStream @is) {
		return Insert(type, len, @is, false);
	}

	/// <summary>
	/// Insert a loose object into the database. If createDuplicate is true,
	/// write the loose object even if we already have it in the loose or packed
	/// ODB.
	/// </summary>
	/// <param name="type">object type</param>
	/// <param name="len">number of bytes to copy</param>
	/// <param name="is">input stream</param>
	/// <param name="createDuplicate">
	/// whether to insert a duplicate if an object with this id
	///            already exists
	/// </param>
	/// <returns>ObjectId the name of the object</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	internal virtual ObjectId Insert(int type, long len, InputStream @is, bool createDuplicate) {
		if (len <= Buffer().Length) {
			byte[] buf = Buffer();
			int actLen = IO.ReadFully(@is, buf, 0);
			return Insert(type, buf, 0, actLen, createDuplicate);
		}
		SHA1 md = Digest();
		File tmp = ToTemp(md, type, len, @is);
		ObjectId id = md.ToObjectId();
		return InsertOneObject(tmp, id, createDuplicate);
	}

	private ObjectId InsertOneObject(File tmp, ObjectId id, bool createDuplicate) {
		switch (db.InsertUnpackedObject(tmp, id, createDuplicate).Ordinal()) {
		case 0 /* INSERTED */:
		case 1 /* EXISTS_PACKED */:
		case 2 /* EXISTS_LOOSE */:
			return id;
		case 3 /* FAILURE */:
		default:
			break;
		}
		File dst = db.FileFor(id);
		throw new ObjectWritingException(MessageFormat.Format(JGitText.Get().unableToCreateNewObject, dst));
	}

	public override PackParser NewPackParser(InputStream @in) {
		return new ObjectDirectoryPackParser(db, @in);
	}

	public override ObjectReader NewReader() {
		return new WindowCursor(db, this);
	}

	public override void Flush() {
		// Do nothing. Loose objects are immediately visible.
	}

	public override void Close() {
		if (deflate != null) {
			try {
				deflate.End();
			}
			finally {
				deflate = null;
			}
		}
	}

	private File ToTemp(SHA1 md, int type, long len, InputStream @is) {
		bool delete = true;
		File tmp = NewTempFile();
		try {
			using (FileOutputStream fOut = new FileOutputStream(tmp))
			{
				try {
					OutputStream @out = fOut;
					if (config.FSyncObjectFiles) {
						@out = Channels.NewOutputStream(fOut.GetChannel());
					}
					DeflaterOutputStream cOut = Compress(@out);
					ObjectDirectoryInserter.SHA1OutputStream dOut = new ObjectDirectoryInserter.SHA1OutputStream(cOut, md);
					WriteHeader(dOut, type, len);
					byte[] buf = Buffer();
					while (len > 0) {
						int n = @is.Read(buf, 0, (int)JavaMath.Min(len, buf.Length));
						if (n <= 0) {
							throw ShortInput(len);
						}
						dOut.Write(buf, 0, n);
						len -= n;
					}
					dOut.Flush();
					cOut.Finish();
				}
				finally {
					if (config.FSyncObjectFiles) {
						fOut.GetChannel().Force(true);
					}
				}
				delete = false;
				return tmp;
			}
		}
		finally {
			if (delete) {
				FileUtils.Delete(tmp, FileUtils.RETRY | FileUtils.SKIP_MISSING);
			}
		}
	}

	private File ToTemp(int type, byte[] buf, int pos, int len) {
		bool delete = true;
		File tmp = NewTempFile();
		try {
			using (FileOutputStream fOut = new FileOutputStream(tmp))
			{
				try {
					OutputStream @out = fOut;
					if (config.FSyncObjectFiles) {
						@out = Channels.NewOutputStream(fOut.GetChannel());
					}
					DeflaterOutputStream cOut = Compress(@out);
					WriteHeader(cOut, type, len);
					cOut.Write(buf, pos, len);
					cOut.Finish();
				}
				finally {
					if (config.FSyncObjectFiles) {
						fOut.GetChannel().Force(true);
					}
				}
				delete = false;
				return tmp;
			}
		}
		finally {
			if (delete) {
				FileUtils.Delete(tmp, FileUtils.RETRY | FileUtils.SKIP_MISSING);
			}
		}
	}

	internal virtual void WriteHeader(OutputStream @out, int type, long len) {
		@out.Write(Constants.EncodedTypeString(type));
		@out.Write((sbyte)(unchecked((byte)(' '))));
		@out.Write(Constants.EncodeASCII(len));
		@out.Write((sbyte)(unchecked((byte)(0))));
	}

	internal virtual File NewTempFile() {
		return File.CreateTempFile("noz", null, db.Directory);
		//$NON-NLS-1$
	}

	internal virtual DeflaterOutputStream Compress(OutputStream @out) {
		if (deflate == null) {
			deflate = new Deflater(config.Compression);
		}
		else {
			deflate.Reset();
		}
		return new DeflaterOutputStream(@out, deflate, 8192);
	}

	private static System.IO.EndOfStreamException ShortInput(long missing) {
		return new System.IO.EndOfStreamException(MessageFormat.Format(JGitText.Get().inputDidntMatchLength, Long.ValueOf(missing)));
	}

	internal class SHA1OutputStream : FilterOutputStream {
		internal readonly SHA1 md;

		internal SHA1OutputStream(OutputStream @out, SHA1 md) : base(@out) {
			this.md = md;
		}

		public override void Write(int b) {
			md.Update((byte)b);
			@out.Write(b);
		}

		public override void Write(byte[] @in, int p, int n) {
			md.Update(@in, p, n);
			@out.Write(@in, p, n);
		}
	}
}
