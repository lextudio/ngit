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

/// <summary>Exception thrown when encounters a corrupt pack index file.</summary>
public class CorruptPackIndexException : System.Exception {
	/// <summary>The error type of a corrupt index file.</summary>
	public class ErrorType : Sharpen.Enum {
		/// <summary>Offset does not match index in pack file.</summary>
		[Sharpen.JavaName("MISMATCH_OFFSET")] public static readonly ErrorType MismatchOffset = (ErrorType)new ErrorType().Init("MISMATCH_OFFSET", 0);

		/// <summary>CRC does not match CRC of the object data in pack file.</summary>
		[Sharpen.JavaName("MISMATCH_CRC")] public static readonly ErrorType MismatchCrc = (ErrorType)new ErrorType().Init("MISMATCH_CRC", 1);

		/// <summary>CRC is not present in index file.</summary>
		[Sharpen.JavaName("MISSING_CRC")] public static readonly ErrorType MissingCrc = (ErrorType)new ErrorType().Init("MISSING_CRC", 2);

		/// <summary>Object in pack is not present in index file.</summary>
		[Sharpen.JavaName("MISSING_OBJ")] public static readonly ErrorType MissingObj = (ErrorType)new ErrorType().Init("MISSING_OBJ", 3);

		/// <summary>Object in index file is not present in pack file.</summary>
		[Sharpen.JavaName("UNKNOWN_OBJ")] public static readonly ErrorType UnknownObj = (ErrorType)new ErrorType().Init("UNKNOWN_OBJ", 4);

		private static readonly ErrorType[] values_ = { MismatchOffset, MismatchCrc, MissingCrc, MissingObj, UnknownObj };

		public static ErrorType[] Values() {
			return (ErrorType[])values_.Clone();
		}

		public static ErrorType ValueOf(string name) {
			return (ErrorType)Sharpen.Enum.ValueOf(typeof(ErrorType), name);
		}
	}

	private CorruptPackIndexException.ErrorType errorType;

	/// <summary>Report a specific error condition discovered in an index file.</summary>
	/// <param name="message">the error message.</param>
	/// <param name="errorType">the error type of corruption.</param>
	public CorruptPackIndexException(string message, CorruptPackIndexException.ErrorType errorType) : base(message) {
		this.errorType = errorType;
	}

	/// <summary>Specific the reason of the corrupt index file.</summary>
	/// <returns>error condition or null.</returns>
	public virtual CorruptPackIndexException.ErrorType GetErrorType() {
		return errorType;
	}
}
