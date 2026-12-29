/*
 * Copyright (C) 2016, Google Inc. and others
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

/*
 * Statistics about {@link org.eclipse.jgit.transport.PackParser}.
 *
 * @since 4.6
 */
public class ReceivedPackStatistics {
	private long numBytesRead;

	private long numBytesDuplicated;

	private long numWholeCommit;

	private long numWholeTree;

	private long numWholeBlob;

	private long numWholeTag;

	private long numOfsDelta;

	private long numRefDelta;

	private long numObjectsDuplicated;

	private long numDeltaCommit;

	private long numDeltaTree;

	private long numDeltaBlob;

	private long numDeltaTag;

	private long timeNegotiating;

	private long timeReceiving;

	private long timeCheckingConnectivity;

	private long timePreReceiveHooks;

	private long timeProcessingCommands;

	/*
	 * Get number of bytes read from the input stream
	 *
	 * @return number of bytes read from the input stream
	 */
	public virtual long GetNumBytesRead() {
		return numBytesRead;
	}

	/*
	 * Get number of bytes of objects already in the local database
	 *
	 * @return number of bytes of objects appeared in both the pack sent by the
	 *         client and the local database
	 * @since 5.10
	 */
	public virtual long GetNumBytesDuplicated() {
		return numBytesDuplicated;
	}

	/*
	 * Get number of whole commit objects in the pack
	 *
	 * @return number of whole commit objects in the pack
	 */
	public virtual long GetNumWholeCommit() {
		return numWholeCommit;
	}

	/*
	 * Get number of whole tree objects in the pack
	 *
	 * @return number of whole tree objects in the pack
	 */
	public virtual long GetNumWholeTree() {
		return numWholeTree;
	}

	/*
	 * Get number of whole blob objects in the pack
	 *
	 * @return number of whole blob objects in the pack
	 */
	public virtual long GetNumWholeBlob() {
		return numWholeBlob;
	}

	/*
	 * Get number of whole tag objects in the pack
	 *
	 * @return number of whole tag objects in the pack
	 */
	public virtual long GetNumWholeTag() {
		return numWholeTag;
	}

	/*
	 * Get number of offset delta objects in the pack
	 *
	 * @return number of offset delta objects in the pack
	 */
	public virtual long GetNumOfsDelta() {
		return numOfsDelta;
	}

	/*
	 * Get number of ref delta objects in the pack
	 *
	 * @return number of ref delta objects in the pack
	 */
	public virtual long GetNumRefDelta() {
		return numRefDelta;
	}

	/*
	 * Get number of objects already in the local database
	 *
	 * @return number of objects appeared in both the pack sent by the client
	 *         and the local database
	 * @since 5.10
	 */
	public virtual long GetNumObjectsDuplicated() {
		return numObjectsDuplicated;
	}

	/*
	 * Get number of delta commit objects in the pack
	 *
	 * @return number of delta commit objects in the pack
	 */
	public virtual long GetNumDeltaCommit() {
		return numDeltaCommit;
	}

	/*
	 * Get number of delta tree objects in the pack
	 *
	 * @return number of delta tree objects in the pack
	 */
	public virtual long GetNumDeltaTree() {
		return numDeltaTree;
	}

	/*
	 * Get number of delta blob objects in the pack
	 *
	 * @return number of delta blob objects in the pack
	 */
	public virtual long GetNumDeltaBlob() {
		return numDeltaBlob;
	}

	/*
	 * Get number of delta tag objects in the pack
	 *
	 * @return number of delta tag objects in the pack
	 */
	public virtual long GetNumDeltaTag() {
		return numDeltaTag;
	}

	/*
	 * Get time in milliseconds spent in the negotiation phase
	 *
	 * @return time in milliseconds spent in the negotiation phase
	 * @since 7.7
	 */
	public virtual long GetTimeNegotiating() {
		return timeNegotiating;
	}

	/*
	 * Get time in milliseconds spent receiving the pack
	 *
	 * @return time in milliseconds spent receiving the pack
	 * @since 7.7
	 */
	public virtual long GetTimeReceiving() {
		return timeReceiving;
	}

	/*
	 * Get time in milliseconds spent checking the connectivity of the received
	 * pack
	 *
	 * @return time in milliseconds spent checking the connectivity of the
	 *         received pack
	 * @since 7.7
	 */
	public virtual long GetTimeCheckingConnectivity() {
		return timeCheckingConnectivity;
	}

	/*
	 * Get time in milliseconds spent in pre-receive hooks
	 *
	 * @return time in milliseconds spent in pre-receive hooks
	 * @since 7.7
	 */
	public virtual long GetTimePreReceiveHooks() {
		return timePreReceiveHooks;
	}

	/*
	 * Get time in milliseconds spent processing commands (validation
	 * and ref updates)
	 *
	 * @return time in milliseconds spent processing commands
	 * @since 7.7
	 */
	public virtual long GetTimeProcessingCommands() {
		return timeProcessingCommands;
	}

	/* A builder for {@link ReceivedPackStatistics}. */
	public class Builder {
		internal long numBytesRead;

		internal long numBytesDuplicated;

		internal long numWholeCommit;

		internal long numWholeTree;

		internal long numWholeBlob;

		internal long numWholeTag;

		internal long numOfsDelta;

		internal long numRefDelta;

		internal long numObjectsDuplicated;

		internal long numDeltaCommit;

		internal long numDeltaTree;

		internal long numDeltaBlob;

		internal long numDeltaTag;

		internal long timeNegotiating;

		internal long timeReceiving;

		internal long timeCheckingConnectivity;

		internal long timePreReceiveHooks;

		internal long timeProcessingCommands;

		/*
		 * Initialize from an existing ReceivedPackStatistics.
		 *
		 * @param s
		 *            existing ReceivedPackStatistics object
		 * @return new Builder instance
		 * @since 7.7
		 */
		public static ReceivedPackStatistics.Builder ToBuilder(ReceivedPackStatistics s) {
			ReceivedPackStatistics.Builder b = new ReceivedPackStatistics.Builder();
			b.numBytesRead = s.GetNumBytesRead();
			b.numWholeCommit = s.GetNumWholeCommit();
			b.numWholeTree = s.GetNumWholeTree();
			b.numWholeBlob = s.GetNumWholeBlob();
			b.numWholeTag = s.GetNumWholeTag();
			b.numOfsDelta = s.GetNumOfsDelta();
			b.numRefDelta = s.GetNumRefDelta();
			b.numDeltaCommit = s.GetNumDeltaCommit();
			b.numDeltaTree = s.GetNumDeltaTree();
			b.numDeltaBlob = s.GetNumDeltaBlob();
			b.numDeltaTag = s.GetNumDeltaTag();
			b.timeNegotiating = s.GetTimeNegotiating();
			b.timeReceiving = s.GetTimeReceiving();
			b.timeCheckingConnectivity = s.GetTimeCheckingConnectivity();
			b.timePreReceiveHooks = s.GetTimePreReceiveHooks();
			b.timeProcessingCommands = s.GetTimeProcessingCommands();
			return b;
		}

		/*
		 * Set number of bytes read from the input stream
		 *
		 * @param numBytesRead
		 *            number of bytes read from the input stream
		 * @return this
		 */
		public virtual ReceivedPackStatistics.Builder SetNumBytesRead(long numBytesRead) {
			this.numBytesRead = numBytesRead;
			return this;
		}

		/*
		 * Increment additional bytes already in the local database
		 *
		 * @param size
		 *            additional bytes already in the local database
		 * @return this
		 * @since 5.10
		 */
		internal virtual ReceivedPackStatistics.Builder IncrementNumBytesDuplicated(long size) {
			numBytesDuplicated += size;
			return this;
		}

		/*
		 * Increment a whole object count.
		 *
		 * @param type OBJ_COMMIT, OBJ_TREE, OBJ_BLOB, or OBJ_TAG
		 * @return this
		 */
		public virtual ReceivedPackStatistics.Builder AddWholeObject(int type) {
			switch (type) {
			case Constants.OBJ_COMMIT:
				numWholeCommit++;
				break;
			case Constants.OBJ_TREE:
				numWholeTree++;
				break;
			case Constants.OBJ_BLOB:
				numWholeBlob++;
				break;
			case Constants.OBJ_TAG:
				numWholeTag++;
				break;
			default:
				throw new System.ArgumentException(type + " cannot be a whole object");
				//$NON-NLS-1$
			}
			return this;
		}

		/*
		 * @param timeNegotiating
		 *            time in milliseconds spent in the negotiation phase
		 * @return this
		 * @since 7.7
		 */
		public virtual ReceivedPackStatistics.Builder SetTimeNegotiating(long timeNegotiating) {
			this.timeNegotiating = timeNegotiating;
			return this;
		}

		/*
		 * @param timeReceiving
		 *            time in milliseconds spent receiving the pack
		 * @return this
		 * @since 7.7
		 */
		public virtual ReceivedPackStatistics.Builder SetTimeReceiving(long timeReceiving) {
			this.timeReceiving = timeReceiving;
			return this;
		}

		/*
		 * @param timeCheckingConnectivity
		 *            time in milliseconds spent checking the connectivity of
		 *            the received pack
		 * @return this
		 * @since 7.7
		 */
		public virtual ReceivedPackStatistics.Builder SetTimeCheckingConnectivity(long timeCheckingConnectivity) {
			this.timeCheckingConnectivity = timeCheckingConnectivity;
			return this;
		}

		/*
		 * @param timePreReceiveHooks
		 *                            time in milliseconds spent in pre-receive hooks
		 * @return this
		 * @since 7.7
		 */
		public virtual ReceivedPackStatistics.Builder SetTimePreReceiveHooks(long timePreReceiveHooks) {
			this.timePreReceiveHooks = timePreReceiveHooks;
			return this;
		}

		/*
		 * @param timeProcessingCommands
		 *            time in milliseconds spent processing commands
		 * @return this
		 * @since 7.7
		 */
		public virtual ReceivedPackStatistics.Builder SetTimeProcessingCommands(long timeProcessingCommands) {
			this.timeProcessingCommands = timeProcessingCommands;
			return this;
		}

		/*
		 * Increment offset delta
		 *
		 * @return this
		 */
		public virtual ReceivedPackStatistics.Builder AddOffsetDelta() {
			numOfsDelta++;
			return this;
		}

		/*
		 * Increment ref delta
		 *
		 * @return this
		 */
		public virtual ReceivedPackStatistics.Builder AddRefDelta() {
			numRefDelta++;
			return this;
		}

		/*
		 * Increment the duplicated object count.
		 *
		 * @return this
		 * @since 5.10
		 */
		internal virtual ReceivedPackStatistics.Builder IncrementObjectsDuplicated() {
			numObjectsDuplicated++;
			return this;
		}

		/*
		 * Increment a delta object count.
		 *
		 * @param type OBJ_COMMIT, OBJ_TREE, OBJ_BLOB, or OBJ_TAG
		 * @return this
		 */
		public virtual ReceivedPackStatistics.Builder AddDeltaObject(int type) {
			switch (type) {
			case Constants.OBJ_COMMIT:
				numDeltaCommit++;
				break;
			case Constants.OBJ_TREE:
				numDeltaTree++;
				break;
			case Constants.OBJ_BLOB:
				numDeltaBlob++;
				break;
			case Constants.OBJ_TAG:
				numDeltaTag++;
				break;
			default:
				throw new System.ArgumentException("delta should be a delta to a whole object. " + type + " cannot be a whole object");
				//$NON-NLS-1$
			}
			return this;
		}

		internal virtual ReceivedPackStatistics Build() {
			ReceivedPackStatistics s = new ReceivedPackStatistics();
			s.numBytesRead = numBytesRead;
			s.numBytesDuplicated = numBytesDuplicated;
			s.numWholeCommit = numWholeCommit;
			s.numWholeTree = numWholeTree;
			s.numWholeBlob = numWholeBlob;
			s.numWholeTag = numWholeTag;
			s.numOfsDelta = numOfsDelta;
			s.numRefDelta = numRefDelta;
			s.numDeltaCommit = numDeltaCommit;
			s.numDeltaTree = numDeltaTree;
			s.numDeltaBlob = numDeltaBlob;
			s.numDeltaTag = numDeltaTag;
			s.numObjectsDuplicated = numObjectsDuplicated;
			s.timeNegotiating = timeNegotiating;
			s.timeReceiving = timeReceiving;
			s.timeCheckingConnectivity = timeCheckingConnectivity;
			s.timePreReceiveHooks = timePreReceiveHooks;
			s.timeProcessingCommands = timeProcessingCommands;
			return s;
		}
	}
}
