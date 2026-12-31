/*
 * Copyright (C) 2010, Mathias Kinzler <mathias.kinzler@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;

/// <summary>Encapsulates the result of a <see cref="CheckoutCommand"/></summary>
public class CheckoutResult {
	/// <summary>The <see cref="CheckoutResult.Status.ERROR"/> result;</summary>
	public static readonly CheckoutResult ERROR_RESULT = new CheckoutResult(CheckoutResult.Status.ERROR, null);

	/// <summary>The <see cref="CheckoutResult.Status.NOT_TRIED"/> result;</summary>
	public static readonly CheckoutResult NOT_TRIED_RESULT = new CheckoutResult(CheckoutResult.Status.NOT_TRIED, null);

	/// <summary>The status</summary>
	public class Status : Sharpen.Enum {
		/// <summary>The call() method has not yet been executed</summary>
		public static readonly Status NOT_TRIED = (Status)new Status().Init("NOT_TRIED", 0);

		/// <summary>Checkout completed normally</summary>
		public static readonly Status OK = (Status)new Status().Init("OK", 1);

		/// <summary>Checkout has not completed because of checkout conflicts</summary>
		public static readonly Status CONFLICTS = (Status)new Status().Init("CONFLICTS", 2);

		/// <summary>Checkout has completed, but some files could not be deleted</summary>
		public static readonly Status NONDELETED = (Status)new Status().Init("NONDELETED", 3);

		/// <summary>An Exception occurred during checkout</summary>
		public static readonly Status ERROR = (Status)new Status().Init("ERROR", 4);

		private static readonly Status[] values_ = { NOT_TRIED, OK, CONFLICTS, NONDELETED, ERROR };

		public static Status[] Values() {
			return (Status[])values_.Clone();
		}

		public static Status ValueOf(string name) {
			return (Status)Sharpen.Enum.ValueOf(typeof(Status), name);
		}
	}

	private readonly CheckoutResult.Status myStatus;

	private readonly List<string> conflictList;

	private readonly List<string> undeletedList;

	private readonly List<string> modifiedList;

	private readonly List<string> removedList;

	/// <summary>
	/// Create a new fail result. If status is <see cref="CheckoutResult.Status.CONFLICTS"/>,
	/// <c>fileList</c> is a list of conflicting files, if status is
	/// <see cref="CheckoutResult.Status.NONDELETED"/>, <c>fileList</c> is a list of not deleted
	/// files. All other values ignore <c>fileList</c>. To create a result
	/// for <see cref="CheckoutResult.Status.OK"/>, see <c>CheckoutResult(List, List)</c>.
	/// </summary>
	/// <param name="status">the failure status</param>
	/// <param name="fileList">
	/// the list of files to store, status has to be either
	///            <see cref="CheckoutResult.Status.CONFLICTS"/> or <see cref="CheckoutResult.Status.NONDELETED"/>.
	/// </param>
	internal CheckoutResult(CheckoutResult.Status status, List<string> fileList) : this(status, fileList, null, null) {
	}

	/// <summary>
	/// Create a new fail result. If status is <see cref="CheckoutResult.Status.CONFLICTS"/>,
	/// <c>fileList</c> is a list of conflicting files, if status is
	/// <see cref="CheckoutResult.Status.NONDELETED"/>, <c>fileList</c> is a list of not deleted
	/// files. All other values ignore <c>fileList</c>. To create a result
	/// for <see cref="CheckoutResult.Status.OK"/>, see <c>CheckoutResult(List, List)</c>.
	/// </summary>
	/// <param name="status">the failure status</param>
	/// <param name="fileList">
	/// the list of files to store, status has to be either
	///            <see cref="CheckoutResult.Status.CONFLICTS"/> or <see cref="CheckoutResult.Status.NONDELETED"/>.
	/// </param>
	/// <param name="modified">the modified files</param>
	/// <param name="removed">the removed files.</param>
	internal CheckoutResult(CheckoutResult.Status status, List<string> fileList, List<string> modified, List<string> removed) {
		myStatus = status;
		if (status == CheckoutResult.Status.CONFLICTS) {
			this.conflictList = fileList;
		}
		else {
			this.conflictList = new ArrayList<string>(0);
		}
		if (status == CheckoutResult.Status.NONDELETED) {
			this.undeletedList = fileList;
		}
		else {
			this.undeletedList = new ArrayList<string>(0);
		}
		this.modifiedList = modified;
		this.removedList = removed;
	}

	/// <summary>Create a new OK result with modified and removed files.</summary>
	/// <param name="modified">the modified files</param>
	/// <param name="removed">the removed files.</param>
	internal CheckoutResult(List<string> modified, List<string> removed) {
		myStatus = CheckoutResult.Status.OK;
		this.conflictList = new ArrayList<string>(0);
		this.undeletedList = new ArrayList<string>(0);
		this.modifiedList = modified;
		this.removedList = removed;
	}

	/// <summary>Get status</summary>
	/// <returns>the status</returns>
	public virtual CheckoutResult.Status GetStatus() {
		return myStatus;
	}

	/// <summary>Get list of file that created a checkout conflict</summary>
	/// <value>
	/// the list of files that created a checkout conflict, or an empty
	///         list if <see cref="CheckoutResult.GetStatus"/> is not
	///         <see cref="CheckoutResult.Status.CONFLICTS"/>;
	/// </value>
	public virtual List<string> ConflictList => conflictList;

	/// <summary>Get the list of files that could not be deleted during checkout</summary>
	/// <value>
	/// the list of files that could not be deleted during checkout, or
	///         an empty list if <see cref="CheckoutResult.GetStatus"/> is not
	///         <see cref="CheckoutResult.Status.NONDELETED"/>;
	/// </value>
	public virtual List<string> UndeletedList => undeletedList;

	/// <summary>Get the list of files that where modified during checkout</summary>
	/// <value>
	/// the list of files that where modified during checkout, or an
	///         empty list if <see cref="CheckoutResult.GetStatus"/> is not
	///         <see cref="CheckoutResult.Status.OK"/>
	/// </value>
	public virtual List<string> ModifiedList => modifiedList;

	/// <summary>Get the list of files that where removed during checkout</summary>
	/// <value>
	/// the list of files that where removed during checkout, or an empty
	///         list if <see cref="CheckoutResult.GetStatus"/> is not
	///         <see cref="CheckoutResult.Status.OK"/>
	/// </value>
	public virtual List<string> RemovedList => removedList;
}
