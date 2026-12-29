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
using CoreConfig = NGit.CoreConfig;
using SystemReader = NGit.Util.SystemReader;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeOptions = NGit.Treewalk.WorkingTreeOptions;

/*
 * Utility used to create input and output stream wrappers for
 * {@link org.eclipse.jgit.lib.CoreConfig.EolStreamType}
 *
 * @since 4.3
 */
public sealed class EolStreamTypeUtil {
	private EolStreamTypeUtil() {
	}

	/*
	 * Convenience method used to detect if CRLF conversion has been configured
	 * using the
	 * <ul>
	 * <li>global repo options</li>
	 * <li>global attributes</li>
	 * <li>info attributes</li>
	 * <li>working tree .gitattributes</li>
	 * </ul>
	 *
	 * @param op
	 *            is the
	 *            {@link org.eclipse.jgit.treewalk.TreeWalk.OperationType} of
	 *            the current traversal
	 * @param options
	 *            are the {@link org.eclipse.jgit.lib.Config} options with key
	 *            {@link org.eclipse.jgit.treewalk.WorkingTreeOptions#KEY}
	 * @param attrs
	 *            are the {@link org.eclipse.jgit.attributes.Attributes} of the
	 *            file for which the
	 *            {@link org.eclipse.jgit.lib.CoreConfig.EolStreamType} is to be
	 *            detected
	 * @return the stream conversion
	 *         {@link org.eclipse.jgit.lib.CoreConfig.EolStreamType} to be
	 *         performed for the selected
	 *         {@link org.eclipse.jgit.treewalk.TreeWalk.OperationType}
	 */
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

	/*
	 * Wrap the input stream depending on
	 * {@link org.eclipse.jgit.lib.CoreConfig.EolStreamType}.
	 *
	 * @param in
	 *            original stream
	 * @param conversion
	 *            to be performed
	 * @return the converted stream depending on
	 *         {@link org.eclipse.jgit.lib.CoreConfig.EolStreamType}
	 */
	public static InputStream WrapInputStream(InputStream @in, CoreConfig.EolStreamType conversion) {
		return WrapInputStream(@in, conversion, false);
	}

	/*
	 * Wrap the input stream depending on
	 * {@link org.eclipse.jgit.lib.CoreConfig.EolStreamType}.
	 *
	 * @param in
	 *            original stream
	 * @param conversion
	 *            to be performed
	 * @param forCheckout
	 *            whether the stream is for checking out from the repository
	 * @return the converted stream depending on
	 *         {@link org.eclipse.jgit.lib.CoreConfig.EolStreamType}
	 * @since 5.9
	 */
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

	/*
	 * Wrap the output stream depending on
	 * {@link org.eclipse.jgit.lib.CoreConfig.EolStreamType}.
	 *
	 * @param out
	 *            original stream
	 * @param conversion
	 *            to be performed
	 * @return the converted stream depending on
	 *         {@link org.eclipse.jgit.lib.CoreConfig.EolStreamType}
	 */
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
		switch (options.GetAutoCRLF().Ordinal()) {
		case 1 /* TRUE */:
		case 2 /* INPUT */:
			return CoreConfig.EolStreamType.AUTO_LF;
		case 0 /* FALSE */:
			return CoreConfig.EolStreamType.DIRECT;
		}
		return CoreConfig.EolStreamType.DIRECT;
	}

	private static CoreConfig.EolStreamType GetOutputFormat(WorkingTreeOptions options) {
		switch (options.GetAutoCRLF().Ordinal()) {
		case 1 /* TRUE */:
			return CoreConfig.EolStreamType.TEXT_CRLF;
		case 2 /* INPUT */:
			return CoreConfig.EolStreamType.DIRECT;
		default:
			break;
			// no decision
		}
		switch (options.GetEOL().Ordinal()) {
		case 0 /* CRLF */:
			return CoreConfig.EolStreamType.TEXT_CRLF;
		case 2 /* NATIVE */:
			if (SystemReader.GetInstance().IsWindows()) {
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
		switch (options.GetAutoCRLF().Ordinal()) {
		case 1 /* TRUE */:
			return CoreConfig.EolStreamType.AUTO_CRLF;
		default:
			break;
			// no decision
		}
		return CoreConfig.EolStreamType.DIRECT;
	}
}
