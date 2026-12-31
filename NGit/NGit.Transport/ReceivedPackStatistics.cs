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
	public virtual long NumBytesRead => numBytesRead;

	/*
	 * Get number of bytes of objects already in the local database
	 *
	 * @return number of bytes of objects appeared in both the pack sent by the
	 *         client and the local database
	 * @since 5.10
	 */
	public virtual long NumBytesDuplicated => numBytesDuplicated;

	/*
	 * Get number of whole commit objects in the pack
	 *
	 * @return number of whole commit objects in the pack
	 */
	public virtual long NumWholeCommit => numWholeCommit;

	/*
	 * Get number of whole tree objects in the pack
	 *
	 * @return number of whole tree objects in the pack
	 */
	public virtual long NumWholeTree => numWholeTree;

	/*
	 * Get number of whole blob objects in the pack
	 *
	 * @return number of whole blob objects in the pack
	 */
	public virtual long NumWholeBlob => numWholeBlob;

	/*
	 * Get number of whole tag objects in the pack
	 *
	 * @return number of whole tag objects in the pack
	 */
	public virtual long NumWholeTag => numWholeTag;

	/*
	 * Get number of offset delta objects in the pack
	 *
	 * @return number of offset delta objects in the pack
	 */
	public virtual long NumOfsDelta => numOfsDelta;

	/*
	 * Get number of ref delta objects in the pack
	 *
	 * @return number of ref delta objects in the pack
	 */
	public virtual long NumRefDelta => numRefDelta;

	/*
	 * Get number of objects already in the local database
	 *
	 * @return number of objects appeared in both the pack sent by the client
	 *         and the local database
	 * @since 5.10
	 */
	public virtual long NumObjectsDuplicated => numObjectsDuplicated;

	/*
	 * Get number of delta commit objects in the pack
	 *
	 * @return number of delta commit objects in the pack
	 */
	public virtual long NumDeltaCommit => numDeltaCommit;

	/*
	 * Get number of delta tree objects in the pack
	 *
	 * @return number of delta tree objects in the pack
	 */
	public virtual long NumDeltaTree => numDeltaTree;

	/*
	 * Get number of delta blob objects in the pack
	 *
	 * @return number of delta blob objects in the pack
	 */
	public virtual long NumDeltaBlob => numDeltaBlob;

	/*
	 * Get number of delta tag objects in the pack
	 *
	 * @return number of delta tag objects in the pack
	 */
	public virtual long NumDeltaTag => numDeltaTag;

	/*
	 * Get time in milliseconds spent in the negotiation phase
	 *
	 * @return time in milliseconds spent in the negotiation phase
	 * @since 7.7
	 */
	public virtual long TimeNegotiating => timeNegotiating;

	/*
	 * Get time in milliseconds spent receiving the pack
	 *
	 * @return time in milliseconds spent receiving the pack
	 * @since 7.7
	 */
	public virtual long TimeReceiving => timeReceiving;

	/*
	 * Get time in milliseconds spent checking the connectivity of the received
	 * pack
	 *
	 * @return time in milliseconds spent checking the connectivity of the
	 *         received pack
	 * @since 7.7
	 */
	public virtual long TimeCheckingConnectivity => timeCheckingConnectivity;

	/*
	 * Get time in milliseconds spent in pre-receive hooks
	 *
	 * @return time in milliseconds spent in pre-receive hooks
	 * @since 7.7
	 */
	public virtual long TimePreReceiveHooks => timePreReceiveHooks;

	/*
	 * Get time in milliseconds spent processing commands (validation
	 * and ref updates)
	 *
	 * @return time in milliseconds spent processing commands
	 * @since 7.7
	 */
	public virtual long TimeProcessingCommands => timeProcessingCommands;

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
			b.numBytesRead = s.NumBytesRead;
			b.numWholeCommit = s.NumWholeCommit;
			b.numWholeTree = s.NumWholeTree;
			b.numWholeBlob = s.NumWholeBlob;
			b.numWholeTag = s.NumWholeTag;
			b.numOfsDelta = s.NumOfsDelta;
			b.numRefDelta = s.NumRefDelta;
			b.numDeltaCommit = s.NumDeltaCommit;
			b.numDeltaTree = s.NumDeltaTree;
			b.numDeltaBlob = s.NumDeltaBlob;
			b.numDeltaTag = s.NumDeltaTag;
			b.timeNegotiating = s.TimeNegotiating;
			b.timeReceiving = s.TimeReceiving;
			b.timeCheckingConnectivity = s.TimeCheckingConnectivity;
			b.timePreReceiveHooks = s.TimePreReceiveHooks;
			b.timeProcessingCommands = s.TimeProcessingCommands;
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
