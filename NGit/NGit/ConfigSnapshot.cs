/*
 * Copyright (C) 2010, Mathias Kinzler <mathias.kinzler@sap.com>
 * Copyright (C) 2009, Constantine Plotnikov <constantine.plotnikov@gmail.com>
 * Copyright (C) 2007, Dave Watson <dwatson@mimvista.com>
 * Copyright (C) 2008-2012, Google Inc.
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

internal class ConfigSnapshot {
	internal readonly List<ConfigLine> entryList;

	internal readonly Map<object, object> cache;

	internal readonly ConfigSnapshot baseState;

	internal volatile List<ConfigLine> sorted;

	internal volatile ConfigSnapshot.SectionNames names;

	internal ConfigSnapshot(List<ConfigLine> entries, ConfigSnapshot @base) {
		entryList = entries;
		cache = new ConcurrentHashMap<object, object>(16, 0.75f, 1);
		baseState = @base;
	}

	internal virtual Set<string> GetSections() {
		return Names().sections;
	}

	internal virtual Set<string> GetSubsections(string section) {
		Map<string, Set<string>> m = Names().subsections;
		Set<string> r = m.Get(section);
		if (r == null) {
			r = m.Get(StringUtils.ToLowerCase(section));
		}
		if (r == null) {
			return Collections.EmptySet<string>();
		}
		return Collections.UnmodifiableSet<string>(r);
	}

	internal virtual Set<string> GetNames(string section, string subsection) {
		return GetNames(section, subsection, false);
	}

	internal virtual Set<string> GetNames(string section, string subsection, bool recursive) {
		Map<string, string> m = GetNamesInternal(section, subsection, recursive);
		return new ConfigSnapshot.CaseFoldingSet(m);
	}

	private Map<string, string> GetNamesInternal(string section, string subsection, bool recursive) {
		List<ConfigLine> s = Sorted();
		int idx = Find(s, section, subsection, "");
		//$NON-NLS-1$
		if (idx < 0) {
			idx = -(idx + 1);
		}
		Map<string, string> m = new LinkedHashMap<string, string>();
		while (idx < s.Size()) {
			ConfigLine e = s.Get(idx++);
			if (!e.Match(section, subsection)) {
				break;
			}
			if (e.name == null) {
				continue;
			}
			string l = StringUtils.ToLowerCase(e.name);
			if (!m.ContainsKey(l)) {
				m.Put(l, e.name);
			}
		}
		if (recursive && baseState != null) {
			m.PutAll(baseState.GetNamesInternal(section, subsection, recursive));
		}
		return m;
	}

	internal virtual string[] Get(string section, string subsection, string name) {
		List<ConfigLine> s = Sorted();
		int idx = Find(s, section, subsection, name);
		if (idx < 0) {
			return null;
		}
		int end = End(s, idx, section, subsection, name);
		string[] r = new string[end - idx];
		for (int i = 0; idx < end; ) {
			r[i++] = s.Get(idx++).value;
		}
		return r;
	}

	private int Find(List<ConfigLine> s, string s1, string s2, string name) {
		int low = 0;
		int high = s.Size();
		while (low < high) {
			int mid = (low + high) >>> 1;
			ConfigLine e = s.Get(mid);
			int cmp = Compare2(s1, s2, name, e.section, e.subsection, e.name);
			if (cmp < 0) {
				high = mid;
			}
			else if (cmp == 0) {
				return First(s, mid, s1, s2, name);
			}
			else {
				low = mid + 1;
			}
		}
		return -(low + 1);
	}

	private int First(List<ConfigLine> s, int i, string s1, string s2, string n) {
		while (0 < i) {
			if (s.Get(i - 1).Match(s1, s2, n)) {
				i--;
			}
			else {
				return i;
			}
		}
		return i;
	}

	private int End(List<ConfigLine> s, int i, string s1, string s2, string n) {
		while (i < s.Size()) {
			if (s.Get(i).Match(s1, s2, n)) {
				i++;
			}
			else {
				return i;
			}
		}
		return i;
	}

	private List<ConfigLine> Sorted() {
		List<ConfigLine> r = sorted;
		if (r == null) {
			sorted = r = Sort(entryList);
		}
		return r;
	}

	private static List<ConfigLine> Sort(List<ConfigLine> @in) {
		List<ConfigLine> sorted = new ArrayList<ConfigLine>(@in.Size());
		foreach (ConfigLine line in @in) {
			if (line.section != null && line.name != null) {
				sorted.Add(line);
			}
		}
		Collections.Sort<ConfigLine>(sorted, new ConfigSnapshot.LineComparator());
		return sorted;
	}

	private static int Compare2(string aSection, string aSubsection, string aName, string bSection, string bSubsection, string bName) {
		int c = StringUtils.CompareIgnoreCase(aSection, bSection);
		if (c != 0) {
			return c;
		}
		if (aSubsection == null && bSubsection != null) {
			return -1;
		}
		if (aSubsection != null && bSubsection == null) {
			return 1;
		}
		if (aSubsection != null) {
			c = StringUtils.CompareWithCase(aSubsection, bSubsection);
			if (c != 0) {
				return c;
			}
		}
		return StringUtils.CompareIgnoreCase(aName, bName);
	}

	internal class LineComparator : Comparator<ConfigLine> {
		public virtual int Compare(ConfigLine a, ConfigLine b) {
			return ConfigSnapshot.Compare2(a.section, a.subsection, a.name, b.section, b.subsection, b.name);
		}
	}

	private ConfigSnapshot.SectionNames Names() {
		ConfigSnapshot.SectionNames n = names;
		if (n == null) {
			names = n = new ConfigSnapshot.SectionNames(this);
		}
		return n;
	}

	internal class SectionNames {
		internal readonly ConfigSnapshot.CaseFoldingSet sections;

		internal readonly Map<string, Set<string>> subsections;

		internal SectionNames(ConfigSnapshot cfg) {
			Map<string, string> sec = new LinkedHashMap<string, string>();
			Map<string, Set<string>> sub = new HashMap<string, Set<string>>();
			while (cfg != null) {
				foreach (ConfigLine e in cfg.entryList) {
					if (e.section == null) {
						continue;
					}
					string l1 = StringUtils.ToLowerCase(e.section);
					if (!sec.ContainsKey(l1)) {
						sec.Put(l1, e.section);
					}
					if (e.subsection == null) {
						continue;
					}
					Set<string> m = sub.Get(l1);
					if (m == null) {
						m = new LinkedHashSet<string>();
						sub.Put(l1, m);
					}
					m.Add(e.subsection);
				}
				cfg = cfg.baseState;
			}
			sections = new ConfigSnapshot.CaseFoldingSet(sec);
			subsections = sub;
		}
	}

	internal class CaseFoldingSet : AbstractSet<string> {
		internal readonly Map<string, string> names;

		internal CaseFoldingSet(Map<string, string> names) {
			this.names = names;
		}

		public override bool Contains(object needle) {
			if (needle is string) {
				string n = (string)needle;
				return names.ContainsKey(n) || names.ContainsKey(StringUtils.ToLowerCase(n));
			}
			return false;
		}

		internal sealed class Iterator_1 : global::Sharpen.Iterator<string> {
			internal Iterator_1(ConfigSnapshot.CaseFoldingSet outer_, global::Sharpen.Iterator<string> val_i) {
				this.outer_ = outer_;
				this.val_i = val_i;
			}

			public bool HasNext() {
				return val_i.HasNext();
			}

			public string Next() {
				return val_i.Next();
			}

			public void Remove() {
				throw new System.NotSupportedException();
			}

			internal readonly global::Sharpen.Iterator<string> val_i;

			internal readonly ConfigSnapshot.CaseFoldingSet outer_;
		}

		public override global::Sharpen.Iterator<string> Iterator() {
			global::Sharpen.Iterator<string> i = names.Values().Iterator();
			return new Iterator_1(this, i);
		}

		public override int Size() {
			return names.Size();
		}
	}
}
