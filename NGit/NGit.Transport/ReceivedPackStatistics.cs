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

/// <summary>Statistics about <see cref="PackParser"/>.</summary>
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

	/// <summary>Get number of bytes read from the input stream</summary>
	/// <value>number of bytes read from the input stream</value>
	public virtual long NumBytesRead => numBytesRead;

	/// <summary>Get number of bytes of objects already in the local database</summary>
	/// <value>
	/// number of bytes of objects appeared in both the pack sent by the
	///         client and the local database
	/// </value>
	public virtual long NumBytesDuplicated => numBytesDuplicated;

	/// <summary>Get number of whole commit objects in the pack</summary>
	/// <value>number of whole commit objects in the pack</value>
	public virtual long NumWholeCommit => numWholeCommit;

	/// <summary>Get number of whole tree objects in the pack</summary>
	/// <value>number of whole tree objects in the pack</value>
	public virtual long NumWholeTree => numWholeTree;

	/// <summary>Get number of whole blob objects in the pack</summary>
	/// <value>number of whole blob objects in the pack</value>
	public virtual long NumWholeBlob => numWholeBlob;

	/// <summary>Get number of whole tag objects in the pack</summary>
	/// <value>number of whole tag objects in the pack</value>
	public virtual long NumWholeTag => numWholeTag;

	/// <summary>Get number of offset delta objects in the pack</summary>
	/// <value>number of offset delta objects in the pack</value>
	public virtual long NumOfsDelta => numOfsDelta;

	/// <summary>Get number of ref delta objects in the pack</summary>
	/// <value>number of ref delta objects in the pack</value>
	public virtual long NumRefDelta => numRefDelta;

	/// <summary>Get number of objects already in the local database</summary>
	/// <value>
	/// number of objects appeared in both the pack sent by the client
	///         and the local database
	/// </value>
	public virtual long NumObjectsDuplicated => numObjectsDuplicated;

	/// <summary>Get number of delta commit objects in the pack</summary>
	/// <value>number of delta commit objects in the pack</value>
	public virtual long NumDeltaCommit => numDeltaCommit;

	/// <summary>Get number of delta tree objects in the pack</summary>
	/// <value>number of delta tree objects in the pack</value>
	public virtual long NumDeltaTree => numDeltaTree;

	/// <summary>Get number of delta blob objects in the pack</summary>
	/// <value>number of delta blob objects in the pack</value>
	public virtual long NumDeltaBlob => numDeltaBlob;

	/// <summary>Get number of delta tag objects in the pack</summary>
	/// <value>number of delta tag objects in the pack</value>
	public virtual long NumDeltaTag => numDeltaTag;

	/// <summary>Get time in milliseconds spent in the negotiation phase</summary>
	/// <value>time in milliseconds spent in the negotiation phase</value>
	public virtual long TimeNegotiating => timeNegotiating;

	/// <summary>Get time in milliseconds spent receiving the pack</summary>
	/// <value>time in milliseconds spent receiving the pack</value>
	public virtual long TimeReceiving => timeReceiving;

	/// <summary>
	/// Get time in milliseconds spent checking the connectivity of the received
	/// pack
	/// </summary>
	/// <value>
	/// time in milliseconds spent checking the connectivity of the
	///         received pack
	/// </value>
	public virtual long TimeCheckingConnectivity => timeCheckingConnectivity;

	/// <summary>Get time in milliseconds spent in pre-receive hooks</summary>
	/// <value>time in milliseconds spent in pre-receive hooks</value>
	public virtual long TimePreReceiveHooks => timePreReceiveHooks;

	/// <summary>
	/// Get time in milliseconds spent processing commands (validation
	/// and ref updates)
	/// </summary>
	/// <value>time in milliseconds spent processing commands</value>
	public virtual long TimeProcessingCommands => timeProcessingCommands;

	/// <summary>A builder for <see cref="ReceivedPackStatistics"/>.</summary>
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

		/// <summary>Initialize from an existing ReceivedPackStatistics.</summary>
		/// <param name="s">existing ReceivedPackStatistics object</param>
		/// <returns>new Builder instance</returns>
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

		/// <summary>Set number of bytes read from the input stream</summary>
		/// <param name="numBytesRead">number of bytes read from the input stream</param>
		/// <returns>this</returns>
		public virtual ReceivedPackStatistics.Builder SetNumBytesRead(long numBytesRead) {
			this.numBytesRead = numBytesRead;
			return this;
		}

		/// <summary>Increment additional bytes already in the local database</summary>
		/// <param name="size">additional bytes already in the local database</param>
		/// <returns>this</returns>
		internal virtual ReceivedPackStatistics.Builder IncrementNumBytesDuplicated(long size) {
			numBytesDuplicated += size;
			return this;
		}

		/// <summary>Increment a whole object count.</summary>
		/// <param name="type">OBJ_COMMIT, OBJ_TREE, OBJ_BLOB, or OBJ_TAG</param>
		/// <returns>this</returns>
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

		/// <param name="timeNegotiating">time in milliseconds spent in the negotiation phase</param>
		/// <returns>this</returns>
		public virtual ReceivedPackStatistics.Builder SetTimeNegotiating(long timeNegotiating) {
			this.timeNegotiating = timeNegotiating;
			return this;
		}

		/// <param name="timeReceiving">time in milliseconds spent receiving the pack</param>
		/// <returns>this</returns>
		public virtual ReceivedPackStatistics.Builder SetTimeReceiving(long timeReceiving) {
			this.timeReceiving = timeReceiving;
			return this;
		}

		/// <param name="timeCheckingConnectivity">
		/// time in milliseconds spent checking the connectivity of
		///            the received pack
		/// </param>
		/// <returns>this</returns>
		public virtual ReceivedPackStatistics.Builder SetTimeCheckingConnectivity(long timeCheckingConnectivity) {
			this.timeCheckingConnectivity = timeCheckingConnectivity;
			return this;
		}

		/// <param name="timePreReceiveHooks">time in milliseconds spent in pre-receive hooks</param>
		/// <returns>this</returns>
		public virtual ReceivedPackStatistics.Builder SetTimePreReceiveHooks(long timePreReceiveHooks) {
			this.timePreReceiveHooks = timePreReceiveHooks;
			return this;
		}

		/// <param name="timeProcessingCommands">time in milliseconds spent processing commands</param>
		/// <returns>this</returns>
		public virtual ReceivedPackStatistics.Builder SetTimeProcessingCommands(long timeProcessingCommands) {
			this.timeProcessingCommands = timeProcessingCommands;
			return this;
		}

		/// <summary>Increment offset delta</summary>
		/// <returns>this</returns>
		public virtual ReceivedPackStatistics.Builder AddOffsetDelta() {
			numOfsDelta++;
			return this;
		}

		/// <summary>Increment ref delta</summary>
		/// <returns>this</returns>
		public virtual ReceivedPackStatistics.Builder AddRefDelta() {
			numRefDelta++;
			return this;
		}

		/// <summary>Increment the duplicated object count.</summary>
		/// <returns>this</returns>
		internal virtual ReceivedPackStatistics.Builder IncrementObjectsDuplicated() {
			numObjectsDuplicated++;
			return this;
		}

		/// <summary>Increment a delta object count.</summary>
		/// <param name="type">OBJ_COMMIT, OBJ_TREE, OBJ_BLOB, or OBJ_TAG</param>
		/// <returns>this</returns>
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
