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

/*
 * Encapsulates the result of a {@link org.eclipse.jgit.api.CheckoutCommand}
 */
public class CheckoutResult {
	/*
	 * The {@link Status#ERROR} result;
	 */
	public static readonly CheckoutResult ERROR_RESULT = new CheckoutResult(CheckoutResult.Status.ERROR, null);

	/*
	 * The {@link Status#NOT_TRIED} result;
	 */
	public static readonly CheckoutResult NOT_TRIED_RESULT = new CheckoutResult(CheckoutResult.Status.NOT_TRIED, null);

	/*
	 * The status
	 */
	public class Status : Sharpen.Enum {
		/*
		 * The call() method has not yet been executed
		 */
		public static readonly Status NOT_TRIED = (Status)new Status().Init("NOT_TRIED", 0);

		/*
		 * Checkout completed normally
		 */
		public static readonly Status OK = (Status)new Status().Init("OK", 1);

		/*
		 * Checkout has not completed because of checkout conflicts
		 */
		public static readonly Status CONFLICTS = (Status)new Status().Init("CONFLICTS", 2);

		/*
		 * Checkout has completed, but some files could not be deleted
		 */
		public static readonly Status NONDELETED = (Status)new Status().Init("NONDELETED", 3);

		/*
		 * An Exception occurred during checkout
		 */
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

	/*
	 * Create a new fail result. If status is {@link Status#CONFLICTS},
	 * <code>fileList</code> is a list of conflicting files, if status is
	 * {@link Status#NONDELETED}, <code>fileList</code> is a list of not deleted
	 * files. All other values ignore <code>fileList</code>. To create a result
	 * for {@link Status#OK}, see {@link #CheckoutResult(List, List)}.
	 *
	 * @param status
	 *            the failure status
	 * @param fileList
	 *            the list of files to store, status has to be either
	 *            {@link Status#CONFLICTS} or {@link Status#NONDELETED}.
	 */
	internal CheckoutResult(CheckoutResult.Status status, List<string> fileList) : this(status, fileList, null, null) {
	}

	/*
	 * Create a new fail result. If status is {@link Status#CONFLICTS},
	 * <code>fileList</code> is a list of conflicting files, if status is
	 * {@link Status#NONDELETED}, <code>fileList</code> is a list of not deleted
	 * files. All other values ignore <code>fileList</code>. To create a result
	 * for {@link Status#OK}, see {@link #CheckoutResult(List, List)}.
	 *
	 * @param status
	 *            the failure status
	 * @param fileList
	 *            the list of files to store, status has to be either
	 *            {@link Status#CONFLICTS} or {@link Status#NONDELETED}.
	 * @param modified
	 *            the modified files
	 * @param removed
	 *            the removed files.
	 */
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

	/*
	 * Create a new OK result with modified and removed files.
	 *
	 * @param modified
	 *            the modified files
	 * @param removed
	 *            the removed files.
	 */
	internal CheckoutResult(List<string> modified, List<string> removed) {
		myStatus = CheckoutResult.Status.OK;
		this.conflictList = new ArrayList<string>(0);
		this.undeletedList = new ArrayList<string>(0);
		this.modifiedList = modified;
		this.removedList = removed;
	}

	/*
	 * Get status
	 *
	 * @return the status
	 */
	public virtual CheckoutResult.Status GetStatus() {
		return myStatus;
	}

	/*
	 * Get list of file that created a checkout conflict
	 *
	 * @return the list of files that created a checkout conflict, or an empty
	 *         list if {@link #getStatus()} is not
	 *         {@link org.eclipse.jgit.api.CheckoutResult.Status#CONFLICTS};
	 */
	public virtual List<string> GetConflictList() {
		return conflictList;
	}

	/*
	 * Get the list of files that could not be deleted during checkout
	 *
	 * @return the list of files that could not be deleted during checkout, or
	 *         an empty list if {@link #getStatus()} is not
	 *         {@link org.eclipse.jgit.api.CheckoutResult.Status#NONDELETED};
	 */
	public virtual List<string> GetUndeletedList() {
		return undeletedList;
	}

	/*
	 * Get the list of files that where modified during checkout
	 *
	 * @return the list of files that where modified during checkout, or an
	 *         empty list if {@link #getStatus()} is not
	 *         {@link org.eclipse.jgit.api.CheckoutResult.Status#OK}
	 */
	public virtual List<string> GetModifiedList() {
		return modifiedList;
	}

	/*
	 * Get the list of files that where removed during checkout
	 *
	 * @return the list of files that where removed during checkout, or an empty
	 *         list if {@link #getStatus()} is not
	 *         {@link org.eclipse.jgit.api.CheckoutResult.Status#OK}
	 */
	public virtual List<string> GetRemovedList() {
		return removedList;
	}
}
