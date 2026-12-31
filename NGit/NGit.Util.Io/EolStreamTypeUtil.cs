/*
 * Copyright (C) 2015, 2020 Ivan Motsch <ivan.motsch@bsiag.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Io;

using Sharpen;
using Attributes = NGit.Attributes.Attributes;
using Config = NGit.Config;
using CoreConfig = NGit.CoreConfig;
using SystemReader = NGit.Util.SystemReader;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeOptions = NGit.Treewalk.WorkingTreeOptions;

/// <summary>
/// Utility used to create input and output stream wrappers for
/// <see cref="CoreConfig.EolStreamType"/>
/// </summary>
public sealed class EolStreamTypeUtil {
	private EolStreamTypeUtil() {
	}

	/// <summary>
	/// Convenience method used to detect if CRLF conversion has been configured
	/// using the
	/// </summary>
	/// <param name="op">
	/// is the
	///            <see cref="TreeWalk.OperationType"/> of
	///            the current traversal
	/// </param>
	/// <param name="options">
	/// are the <see cref="Config"/> options with key
	///            <see cref="WorkingTreeOptions.KEY"/>
	/// </param>
	/// <param name="attrs">
	/// are the <see cref="Attributes"/> of the
	///            file for which the
	///            <see cref="CoreConfig.EolStreamType"/> is to be
	///            detected
	/// </param>
	/// <returns>
	/// the stream conversion
	///         <see cref="CoreConfig.EolStreamType"/> to be
	///         performed for the selected
	///         <see cref="TreeWalk.OperationType"/>
	/// </returns>
	/// <remarks>
	/// <list type="bullet">
	/// <item><description>global repo options</description></item>
	/// <item><description>global attributes</description></item>
	/// <item><description>info attributes</description></item>
	/// <item><description>working tree .gitattributes</description></item>
	/// </list>
	/// </remarks>
	public static CoreConfig.EolStreamType DetectStreamType(TreeWalk.OperationType op, WorkingTreeOptions options, Attributes attrs) {
		switch (op.Ordinal()) {
		case 1 /* CHECKIN_OP */:
			return CheckInStreamType(options, attrs);
		case 0 /* CHECKOUT_OP */:
			return CheckOutStreamType(options, attrs);
		default:
			throw new System.ArgumentException("unknown OperationType " + op);
			//$NON-NLS-1$
		}
	}

	/// <summary>
	/// Wrap the input stream depending on
	/// <see cref="CoreConfig.EolStreamType"/>.
	/// </summary>
	/// <param name="in">original stream</param>
	/// <param name="conversion">to be performed</param>
	/// <returns>
	/// the converted stream depending on
	///         <see cref="CoreConfig.EolStreamType"/>
	/// </returns>
	public static InputStream WrapInputStream(InputStream @in, CoreConfig.EolStreamType conversion) {
		return WrapInputStream(@in, conversion, false);
	}

	/// <summary>
	/// Wrap the input stream depending on
	/// <see cref="CoreConfig.EolStreamType"/>.
	/// </summary>
	/// <param name="in">original stream</param>
	/// <param name="conversion">to be performed</param>
	/// <param name="forCheckout">whether the stream is for checking out from the repository</param>
	/// <returns>
	/// the converted stream depending on
	///         <see cref="CoreConfig.EolStreamType"/>
	/// </returns>
	public static InputStream WrapInputStream(InputStream @in, CoreConfig.EolStreamType conversion, bool forCheckout) {
		switch (conversion.Ordinal()) {
		case 0 /* TEXT_CRLF */:
			return new AutoCRLFInputStream(@in, false);
		case 1 /* TEXT_LF */:
			return AutoLFInputStream.Create(@in);
		case 2 /* AUTO_CRLF */:
			return new AutoCRLFInputStream(@in, true);
		case 3 /* AUTO_LF */:
			EnumSet<AutoLFInputStream.StreamFlag> flags = forCheckout ? EnumSet.Of<AutoLFInputStream.StreamFlag>(AutoLFInputStream.StreamFlag.DETECT_BINARY, AutoLFInputStream.StreamFlag.FOR_CHECKOUT) : EnumSet.Of<AutoLFInputStream.StreamFlag>(AutoLFInputStream.StreamFlag.DETECT_BINARY);
			return new AutoLFInputStream(@in, flags);
		default:
			return @in;
		}
	}

	/// <summary>
	/// Wrap the output stream depending on
	/// <see cref="CoreConfig.EolStreamType"/>.
	/// </summary>
	/// <param name="out">original stream</param>
	/// <param name="conversion">to be performed</param>
	/// <returns>
	/// the converted stream depending on
	///         <see cref="CoreConfig.EolStreamType"/>
	/// </returns>
	public static OutputStream WrapOutputStream(OutputStream @out, CoreConfig.EolStreamType conversion) {
		switch (conversion.Ordinal()) {
		case 0 /* TEXT_CRLF */:
			return new AutoCRLFOutputStream(@out, false);
		case 2 /* AUTO_CRLF */:
			return new AutoCRLFOutputStream(@out, true);
		case 1 /* TEXT_LF */:
			return new AutoLFOutputStream(@out, false);
		case 3 /* AUTO_LF */:
			return new AutoLFOutputStream(@out, true);
		default:
			return @out;
		}
	}

	private static CoreConfig.EolStreamType CheckInStreamType(WorkingTreeOptions options, Attributes attrs) {
		if (attrs.IsUnset("text")) {
			//$NON-NLS-1$
			// "binary" or "-text" (which is included in the binary expansion)
			return CoreConfig.EolStreamType.DIRECT;
		}
		// old git system
		if (attrs.IsSet("crlf")) {
			//$NON-NLS-1$
			return CoreConfig.EolStreamType.TEXT_LF;
			// Same as isSet("text")
		}
		else if (attrs.IsUnset("crlf")) {
			//$NON-NLS-1$
			return CoreConfig.EolStreamType.DIRECT;
			// Same as isUnset("text")
		}
		else if ("input".Equals(attrs.GetValue("crlf"))) {
			//$NON-NLS-1$ //$NON-NLS-2$
			return CoreConfig.EolStreamType.TEXT_LF;
			// Same as eol=lf
		}
		// new git system
		if ("auto".Equals(attrs.GetValue("text"))) {
			//$NON-NLS-1$ //$NON-NLS-2$
			return CoreConfig.EolStreamType.AUTO_LF;
		}
		string eol = attrs.GetValue("eol");
		//$NON-NLS-1$
		if (eol != null) {
			// check-in is always normalized to LF
			return CoreConfig.EolStreamType.TEXT_LF;
		}
		if (attrs.IsSet("text")) {
			//$NON-NLS-1$
			return CoreConfig.EolStreamType.TEXT_LF;
		}
		switch (options.AutoCRLF.Ordinal()) {
		case 1 /* TRUE */:
		case 2 /* INPUT */:
			return CoreConfig.EolStreamType.AUTO_LF;
		case 0 /* FALSE */:
			return CoreConfig.EolStreamType.DIRECT;
		}
		return CoreConfig.EolStreamType.DIRECT;
	}

	private static CoreConfig.EolStreamType GetOutputFormat(WorkingTreeOptions options) {
		switch (options.AutoCRLF.Ordinal()) {
		case 1 /* TRUE */:
			return CoreConfig.EolStreamType.TEXT_CRLF;
		case 2 /* INPUT */:
			return CoreConfig.EolStreamType.DIRECT;
		default:
			break;
			// no decision
		}
		switch (options.EOL.Ordinal()) {
		case 0 /* CRLF */:
			return CoreConfig.EolStreamType.TEXT_CRLF;
		case 2 /* NATIVE */:
			if (SystemReader.GetInstance().IsWindows) {
				return CoreConfig.EolStreamType.TEXT_CRLF;
			}
			return CoreConfig.EolStreamType.TEXT_LF;
		case 1 /* LF */:
		default:
			break;
		}
		return CoreConfig.EolStreamType.DIRECT;
	}

	private static CoreConfig.EolStreamType CheckOutStreamType(WorkingTreeOptions options, Attributes attrs) {
		if (attrs.IsUnset("text")) {
			//$NON-NLS-1$
			// "binary" or "-text" (which is included in the binary expansion)
			return CoreConfig.EolStreamType.DIRECT;
		}
		// old git system
		if (attrs.IsSet("crlf")) {
			//$NON-NLS-1$
			return GetOutputFormat(options);
			// Same as isSet("text")
		}
		else if (attrs.IsUnset("crlf")) {
			//$NON-NLS-1$
			return CoreConfig.EolStreamType.DIRECT;
			// Same as isUnset("text")
		}
		else if ("input".Equals(attrs.GetValue("crlf"))) {
			//$NON-NLS-1$ //$NON-NLS-2$
			return CoreConfig.EolStreamType.DIRECT;
			// Same as eol=lf
		}
		// new git system
		string eol = attrs.GetValue("eol");
		//$NON-NLS-1$
		if (eol != null) {
			if ("crlf".Equals(eol)) {
				//$NON-NLS-1$
				if ("auto".Equals(attrs.GetValue("text"))) {
					//$NON-NLS-1$ //$NON-NLS-2$
					return CoreConfig.EolStreamType.AUTO_CRLF;
				}
				return CoreConfig.EolStreamType.TEXT_CRLF;
			}
			else if ("lf".Equals(eol)) {
				//$NON-NLS-1$
				return CoreConfig.EolStreamType.DIRECT;
			}
		}
		if (attrs.IsSet("text")) {
			//$NON-NLS-1$
			return GetOutputFormat(options);
		}
		if ("auto".Equals(attrs.GetValue("text"))) {
			//$NON-NLS-1$ //$NON-NLS-2$
			CoreConfig.EolStreamType basic = GetOutputFormat(options);
			switch (basic.Ordinal()) {
			case 0 /* TEXT_CRLF */:
				return CoreConfig.EolStreamType.AUTO_CRLF;
			case 1 /* TEXT_LF */:
				return CoreConfig.EolStreamType.AUTO_LF;
			default:
				return basic;
			}
		}
		switch (options.AutoCRLF.Ordinal()) {
		case 1 /* TRUE */:
			return CoreConfig.EolStreamType.AUTO_CRLF;
		default:
			break;
			// no decision
		}
		return CoreConfig.EolStreamType.DIRECT;
	}
}
