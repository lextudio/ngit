/*
 * Copyright (C) 2010, Mathias Kinzler <mathias.kinzler@sap.com>
 * Copyright (C) 2009, Constantine Plotnikov <constantine.plotnikov@gmail.com>
 * Copyright (C) 2007, Dave Watson <dwatson@mimvista.com>
 * Copyright (C) 2008-2010, Google Inc.
 * Copyright (C) 2009, Google, Inc.
 * Copyright (C) 2009, JetBrains s.r.o.
 * Copyright (C) 2007-2008, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006-2008, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2008, Thad Hughes <thadh@thad.corp.google.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using StringUtils = NGit.Util.StringUtils;

/// <summary>A line in a Git <see cref="Config"/> file.</summary>
internal class ConfigLine {
	/// <summary>The text content before entry.</summary>
	internal string prefix;

	/// <summary>The section name for the entry.</summary>
	internal string section;

	/// <summary>Subsection name.</summary>
	internal string subsection;

	/// <summary>The key name.</summary>
	internal string name;

	/// <summary>The value.</summary>
	internal string value;

	/// <summary>The text content after entry.</summary>
	internal string suffix;

	/// <summary>The source from which this line was included from.</summary>
	internal string includedFrom;

	internal virtual ConfigLine ForValue(string newValue) {
		ConfigLine e = new ConfigLine();
		e.prefix = prefix;
		e.section = section;
		e.subsection = subsection;
		e.name = name;
		e.value = newValue;
		e.suffix = suffix;
		e.includedFrom = includedFrom;
		return e;
	}

	internal virtual bool Match(string aSection, string aSubsection, string aKey) {
		return EqIgnoreCase(section, aSection) && EqSameCase(subsection, aSubsection) && EqIgnoreCase(name, aKey);
	}

	internal virtual bool Match(string aSection, string aSubsection) {
		return EqIgnoreCase(section, aSection) && EqSameCase(subsection, aSubsection);
	}

	private static bool EqIgnoreCase(string a, string b) {
		if (a == null && b == null) {
			return true;
		}
		if (a == null || b == null) {
			return false;
		}
		return StringUtils.EqualsIgnoreCase(a, b);
	}

	private static bool EqSameCase(string a, string b) {
		if (a == null && b == null) {
			return true;
		}
		if (a == null || b == null) {
			return false;
		}
		return a.Equals(b);
	}

	public override string ToString() {
		if (section == null) {
			return "<empty>";
		}
		StringBuilder b = new StringBuilder(section);
		if (subsection != null) {
			b.Append(".").Append(subsection);
		}
		if (name != null) {
			b.Append(".").Append(name);
		}
		if (value != null) {
			b.Append("=").Append(value);
		}
		return b.ToString();
	}
}
