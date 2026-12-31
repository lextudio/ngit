/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Fsck;

using Sharpen;
using CorruptPackIndexException = NGit.Errors.CorruptPackIndexException;
using ObjectChecker = NGit.ObjectChecker;
using ObjectId = NGit.ObjectId;

/// <summary>Holds all fsck errors of a git repository.</summary>
public class FsckError {
	/// <summary>Represents a corrupt object.</summary>
	public class CorruptObject {
		internal readonly ObjectId id;

		internal readonly int type;

		internal readonly ObjectChecker.ErrorType errorType;

		/// <param name="id">the object identifier.</param>
		/// <param name="type">type of the object.</param>
		/// <param name="errorType">kind of error</param>
		public CorruptObject(ObjectId id, int type, ObjectChecker.ErrorType errorType) {
			this.id = id;
			this.type = type;
			this.errorType = errorType;
		}

		/// <summary>Get Id</summary>
		/// <value>identifier of the object.</value>
		public virtual ObjectId Id => id;

		/// <summary>Get type</summary>
		/// <value>type of the object.</value>
		public virtual int Type => type;

		/// <summary>Get error type</summary>
		/// <value>error type of the corruption.</value>
		public virtual ObjectChecker.ErrorType ErrorType => errorType;
	}

	/// <summary>Represents a corrupt pack index file.</summary>
	public class CorruptIndex {
		internal string fileName;

		internal CorruptPackIndexException.ErrorType errorType;

		/// <param name="fileName">the file name of the pack index.</param>
		/// <param name="errorType">
		/// the type of error as reported in
		///            <see cref="CorruptPackIndexException"/>.
		/// </param>
		public CorruptIndex(string fileName, CorruptPackIndexException.ErrorType errorType) {
			this.fileName = fileName;
			this.errorType = errorType;
		}

		/// <summary>Get file name</summary>
		/// <value>the file name of the index file.</value>
		public virtual string FileName => fileName;

		/// <summary>Get error type</summary>
		/// <value>the error type of the corruption.</value>
		public virtual CorruptPackIndexException.ErrorType ErrorType => errorType;
	}

	private readonly Set<FsckError.CorruptObject> corruptObjects = new HashSet<FsckError.CorruptObject>();

	private readonly Set<ObjectId> missingObjects = new HashSet<ObjectId>();

	private readonly Set<FsckError.CorruptIndex> corruptIndices = new HashSet<FsckError.CorruptIndex>();

	private readonly Set<string> nonCommitHeads = new HashSet<string>();

	/// <summary>Get corrupt objects from all pack files</summary>
	/// <value>corrupt objects from all pack files</value>
	public virtual Set<FsckError.CorruptObject> CorruptObjects => corruptObjects;

	/// <summary>Get missing objects that should present in pack files</summary>
	/// <value>missing objects that should present in pack files</value>
	public virtual Set<ObjectId> MissingObjects => missingObjects;

	/// <summary>Get corrupt index files associated with the packs</summary>
	/// <value>corrupt index files associated with the packs</value>
	public virtual Set<FsckError.CorruptIndex> CorruptIndices => corruptIndices;

	/// <summary>Get refs/heads/* which point to non-commit object</summary>
	/// <value>refs/heads/* which point to non-commit object</value>
	public virtual Set<string> NonCommitHeads => nonCommitHeads;
}
