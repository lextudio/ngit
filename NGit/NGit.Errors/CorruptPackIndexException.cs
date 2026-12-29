/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;

/*
 * Exception thrown when encounters a corrupt pack index file.
 *
 * @since 4.9
 */
public class CorruptPackIndexException : System.Exception {
	/* The error type of a corrupt index file. */
	public class ErrorType : Sharpen.Enum {
		/* Offset does not match index in pack file. */
		public static readonly ErrorType MISMATCH_OFFSET = (ErrorType)new ErrorType().Init("MISMATCH_OFFSET", 0);

		/* CRC does not match CRC of the object data in pack file. */
		public static readonly ErrorType MISMATCH_CRC = (ErrorType)new ErrorType().Init("MISMATCH_CRC", 1);

		/* CRC is not present in index file. */
		public static readonly ErrorType MISSING_CRC = (ErrorType)new ErrorType().Init("MISSING_CRC", 2);

		/* Object in pack is not present in index file. */
		public static readonly ErrorType MISSING_OBJ = (ErrorType)new ErrorType().Init("MISSING_OBJ", 3);

		/* Object in index file is not present in pack file. */
		public static readonly ErrorType UNKNOWN_OBJ = (ErrorType)new ErrorType().Init("UNKNOWN_OBJ", 4);

		private static readonly ErrorType[] values_ = { MISMATCH_OFFSET, MISMATCH_CRC, MISSING_CRC, MISSING_OBJ, UNKNOWN_OBJ };

		public static ErrorType[] Values() {
			return (ErrorType[])values_.Clone();
		}

		public static ErrorType ValueOf(string name) {
			return (ErrorType)Sharpen.Enum.ValueOf(typeof(ErrorType), name);
		}
	}

	private CorruptPackIndexException.ErrorType errorType;

	/*
	 * Report a specific error condition discovered in an index file.
	 *
	 * @param message
	 *            the error message.
	 * @param errorType
	 *            the error type of corruption.
	 */
	public CorruptPackIndexException(string message, CorruptPackIndexException.ErrorType errorType) : base(message) {
		this.errorType = errorType;
	}

	/*
	 * Specific the reason of the corrupt index file.
	 *
	 * @return error condition or null.
	 */
	public virtual CorruptPackIndexException.ErrorType GetErrorType() {
		return errorType;
	}
}
