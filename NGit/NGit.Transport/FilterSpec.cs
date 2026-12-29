/*
 * Copyright (C) 2019, Google LLC. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using PackProtocolException = NGit.Errors.PackProtocolException;

/*
 * Represents either a filter specified in a protocol "filter" line, or a
 * placeholder to indicate no filtering.
 *
 * @since 5.4
 */
public sealed class FilterSpec {
	/* Immutable bit-set representation of a set of Git object types. */
	internal class ObjectTypes {
		internal static FilterSpec.ObjectTypes ALL = Allow(Constants.OBJ_BLOB, Constants.OBJ_TREE, Constants.OBJ_COMMIT, Constants.OBJ_TAG);

		internal readonly BigInteger val;

		internal ObjectTypes(BigInteger val) {
			this.val = Objects.RequireNonNull<BigInteger>(val);
		}

		internal static FilterSpec.ObjectTypes Allow(params int[] types) {
			BigInteger bits = BigInteger.ZERO;
			foreach (int type in types) {
				bits = bits.SetBit(type);
			}
			return new FilterSpec.ObjectTypes(bits);
		}

		internal virtual bool Contains(int type) {
			return val.TestBit(type);
		}

		public override bool Equals(object obj) {
			if (!(obj is FilterSpec.ObjectTypes)) {
				return false;
			}
			FilterSpec.ObjectTypes other = (FilterSpec.ObjectTypes)obj;
			return other.val.Equals(val);
		}

		public override int GetHashCode() {
			return val.GetHashCode();
		}
	}

	private readonly FilterSpec.ObjectTypes types;

	private readonly long blobLimit;

	private readonly long treeDepthLimit;

	private FilterSpec(FilterSpec.ObjectTypes types, long blobLimit, long treeDepthLimit) {
		this.types = Objects.RequireNonNull<FilterSpec.ObjectTypes>(types);
		this.blobLimit = blobLimit;
		this.treeDepthLimit = treeDepthLimit;
	}

	/*
	 * Process the content of "filter" line from the protocol. It has a shape
	 * like:
	 *
	 * <ul>
	 *   <li>"blob:none"
	 *   <li>"blob:limit=N", with N &gt;= 0
	 *   <li>"tree:DEPTH", with DEPTH &gt;= 0
	 * </ul>
	 *
	 * @param filterLine
	 *            the content of the "filter" line in the protocol
	 * @return a FilterSpec representing the given filter
	 * @throws PackProtocolException
	 *             invalid filter because due to unrecognized format or
	 *             negative/non-numeric filter.
	 */
	public static FilterSpec FromFilterLine(string filterLine) {
		if (filterLine.Equals("blob:none")) {
			//$NON-NLS-1$
			return WithObjectTypes(FilterSpec.ObjectTypes.Allow(Constants.OBJ_TREE, Constants.OBJ_COMMIT, Constants.OBJ_TAG));
		}
		else if (filterLine.StartsWithOrdinal("blob:limit=")) {
			//$NON-NLS-1$
			long blobLimit = -1;
			try {
				blobLimit = Long.ParseLong(filterLine.Substring("blob:limit=".Length));
				//$NON-NLS-1$
			}
			catch (NumberFormatException e) {
				// Do not change blobLimit so that we throw a
				// PackProtocolException later.
			}
			if (blobLimit >= 0) {
				return WithBlobLimit(blobLimit);
			}
		}
		else if (filterLine.StartsWithOrdinal("tree:")) {
			//$NON-NLS-1$
			long treeDepthLimit = -1;
			try {
				treeDepthLimit = Long.ParseLong(filterLine.Substring("tree:".Length));
				//$NON-NLS-1$
			}
			catch (NumberFormatException e) {
				// Do not change blobLimit so that we throw a
				// PackProtocolException later.
			}
			if (treeDepthLimit >= 0) {
				return WithTreeDepthLimit(treeDepthLimit);
			}
		}
		// Did not match any known filter format.
		throw new PackProtocolException(MessageFormat.Format(JGitText.Get().invalidFilter, filterLine));
	}

	/*
	 * Specify permitted object types
	 *
	 * @param types
	 *            set of permitted object types, for use in "blob:none" and
	 *            "object:none" filters
	 * @return a filter spec which restricts to objects of the specified types
	 */
	internal static FilterSpec WithObjectTypes(FilterSpec.ObjectTypes types) {
		return new FilterSpec(types, -1, -1);
	}

	/*
	 * Specify blob limit
	 *
	 * @param blobLimit
	 *            the blob limit in a "blob:[limit]" filter line
	 * @return a filter spec which filters blobs above a certain size
	 */
	internal static FilterSpec WithBlobLimit(long blobLimit) {
		if (blobLimit < 0) {
			throw new System.ArgumentException("blobLimit cannot be negative: " + blobLimit);
			//$NON-NLS-1$
		}
		return new FilterSpec(FilterSpec.ObjectTypes.ALL, blobLimit, -1);
	}

	/*
	 * Specify tree depth limit
	 *
	 * @param treeDepthLimit
	 *            the tree depth limit in a "tree:[depth]" filter line
	 * @return a filter spec which filters blobs and trees beyond a certain tree
	 *         depth
	 */
	internal static FilterSpec WithTreeDepthLimit(long treeDepthLimit) {
		if (treeDepthLimit < 0) {
			throw new System.ArgumentException("treeDepthLimit cannot be negative: " + treeDepthLimit);
			//$NON-NLS-1$
		}
		return new FilterSpec(FilterSpec.ObjectTypes.ALL, -1, treeDepthLimit);
	}

	/*
	 * A placeholder that indicates no filtering.
	 */
	public static readonly FilterSpec NO_FILTER = new FilterSpec(FilterSpec.ObjectTypes.ALL, -1, -1);

	/*
	 * Whether object type is allowed
	 *
	 * @param type
	 *            a Git object type, such as
	 *            {@link org.eclipse.jgit.lib.Constants#OBJ_BLOB}
	 * @return whether this filter allows objects of the specified type
	 *
	 * @since 5.9
	 */
	public bool AllowsType(int type) {
		return types.Contains(type);
	}

	/*
	 * Get blob size limit
	 *
	 * @return -1 if this filter does not filter blobs based on size, or a
	 *         non-negative integer representing the max size of blobs to allow
	 */
	public long GetBlobLimit() {
		return blobLimit;
	}

	/*
	 * Get tree depth limit
	 *
	 * @return -1 if this filter does not filter blobs and trees based on depth,
	 *         or a non-negative integer representing the max tree depth of
	 *         blobs and trees to fetch
	 */
	public long GetTreeDepthLimit() {
		return treeDepthLimit;
	}

	/*
	 * Whether this filter is a no-op
	 *
	 * @return true if this filter doesn't filter out anything
	 */
	public bool IsNoOp() {
		return types.Equals(FilterSpec.ObjectTypes.ALL) && blobLimit == -1 && treeDepthLimit == -1;
	}

	/*
	 * Get filter line describing this spec
	 *
	 * @return the filter line which describes this spec, e.g. "filter
	 *         blob:limit=42"
	 */
	public string FilterLine() {
		if (IsNoOp()) {
			return null;
		}
		else if (types.Equals(FilterSpec.ObjectTypes.Allow(Constants.OBJ_TREE, Constants.OBJ_COMMIT, Constants.OBJ_TAG)) && blobLimit == -1 && treeDepthLimit == -1) {
			return GitProtocolConstants.OPTION_FILTER + " blob:none";
			//$NON-NLS-1$
		}
		else if (types.Equals(FilterSpec.ObjectTypes.ALL) && blobLimit >= 0 && treeDepthLimit == -1) {
			return GitProtocolConstants.OPTION_FILTER + " blob:limit=" + blobLimit;
			//$NON-NLS-1$
		}
		else if (types.Equals(FilterSpec.ObjectTypes.ALL) && blobLimit == -1 && treeDepthLimit >= 0) {
			return GitProtocolConstants.OPTION_FILTER + " tree:" + treeDepthLimit;
			//$NON-NLS-1$
		}
		else {
			throw new System.InvalidOperationException();
		}
	}
}
