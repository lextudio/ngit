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

/*
 * Holds all fsck errors of a git repository.
 */
public class FsckError {
	/* Represents a corrupt object. */
	public class CorruptObject {
		internal readonly ObjectId id;

		internal readonly int type;

		internal readonly ObjectChecker.ErrorType errorType;

		/*
		 * @param id
		 *            the object identifier.
		 * @param type
		 *            type of the object.
		 * @param errorType
		 *            kind of error
		 */
		public CorruptObject(ObjectId id, int type, ObjectChecker.ErrorType errorType) {
			this.id = id;
			this.type = type;
			this.errorType = errorType;
		}

		/*
		 * Get Id
		 *
		 * @return identifier of the object.
		 */
		public virtual ObjectId GetId() {
			return id;
		}

		/*
		 * Get type
		 *
		 * @return type of the object.
		 */
		public virtual int GetType() {
			return type;
		}

		/*
		 * Get error type
		 *
		 * @return error type of the corruption.
		 */
		public virtual ObjectChecker.ErrorType GetErrorType() {
			return errorType;
		}
	}

	/* Represents a corrupt pack index file. */
	public class CorruptIndex {
		internal string fileName;

		internal CorruptPackIndexException.ErrorType errorType;

		/*
		 * @param fileName
		 *            the file name of the pack index.
		 * @param errorType
		 *            the type of error as reported in
		 *            {@link CorruptPackIndexException}.
		 */
		public CorruptIndex(string fileName, CorruptPackIndexException.ErrorType errorType) {
			this.fileName = fileName;
			this.errorType = errorType;
		}

		/*
		 * Get file name
		 *
		 * @return the file name of the index file.
		 */
		public virtual string GetFileName() {
			return fileName;
		}

		/*
		 * Get error type
		 *
		 * @return the error type of the corruption.
		 */
		public virtual CorruptPackIndexException.ErrorType GetErrorType() {
			return errorType;
		}
	}

	private readonly Set<FsckError.CorruptObject> corruptObjects = new HashSet<FsckError.CorruptObject>();

	private readonly Set<ObjectId> missingObjects = new HashSet<ObjectId>();

	private readonly Set<FsckError.CorruptIndex> corruptIndices = new HashSet<FsckError.CorruptIndex>();

	private readonly Set<string> nonCommitHeads = new HashSet<string>();

	/*
	 * Get corrupt objects from all pack files
	 *
	 * @return corrupt objects from all pack files
	 */
	public virtual Set<FsckError.CorruptObject> GetCorruptObjects() {
		return corruptObjects;
	}

	/*
	 * Get missing objects that should present in pack files
	 *
	 * @return missing objects that should present in pack files
	 */
	public virtual Set<ObjectId> GetMissingObjects() {
		return missingObjects;
	}

	/*
	 * Get corrupt index files associated with the packs
	 *
	 * @return corrupt index files associated with the packs
	 */
	public virtual Set<FsckError.CorruptIndex> GetCorruptIndices() {
		return corruptIndices;
	}

	/*
	 * Get refs/heads/* which point to non-commit object
	 *
	 * @return refs/heads/* which point to non-commit object
	 */
	public virtual Set<string> GetNonCommitHeads() {
		return nonCommitHeads;
	}
}
