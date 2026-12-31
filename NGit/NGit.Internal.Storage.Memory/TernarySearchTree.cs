/*
 * Copyright (C) 2021, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Memory;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using StringUtils = NGit.Util.StringUtils;

/// <summary>
/// A ternary search tree with String keys and generic values.
///
/// TernarySearchTree is a type of trie (sometimes called a prefix tree) where
/// nodes are arranged in a manner similar to a binary search tree, but with up
/// to three children rather than the binary tree's limit of two. Like other
/// prefix trees, a ternary search tree can be used as an associative map
/// structure with the ability for incremental string search. However, ternary
/// search trees are more space efficient compared to standard prefix trees, at
/// the cost of speed.
///
/// Keys must not be null or empty. Values cannot be null.
///
/// This class is thread safe.
/// </summary>
/// <typeparam name="Value">type of values in this tree</typeparam>
public class TernarySearchTree<Value> {
	internal readonly ReadWriteLock @lock;

	internal readonly AtomicInteger size = new AtomicInteger(0);

	internal TernarySearchTree.Node<Value> root;

	/// <summary>Construct a new ternary search tree</summary>
	public TernarySearchTree() {
		@lock = new ReentrantReadWriteLock();
	}

	/// <summary>Get the lock guarding read and write access to the cache.</summary>
	/// <value>lock guarding read and write access to the cache</value>
	public virtual ReadWriteLock Lock => @lock;

	/// <summary>
	/// Replace the tree with a new tree containing all entries provided by an
	/// iterable
	/// </summary>
	/// <param name="loader">iterable providing key-value pairs to load</param>
	/// <returns>number of key-value pairs after replacing finished</returns>
	public virtual int Replace(Iterable<Map.Entry<string, Value>> loader) {
		@lock.WriteLock().Lock();
		try {
			Clear();
			foreach (Map.Entry<string, Value> e in loader) {
				InsertImpl(e.GetKey(), e.GetValue());
			}
		}
		finally {
			@lock.WriteLock().Unlock();
		}
		return size.Get();
	}

	/// <summary>Reload the tree entries provided by loader</summary>
	/// <param name="loader">iterable providing key-value pairs to load</param>
	/// <returns>number of key-value pairs</returns>
	public virtual int Reload(Iterable<Map.Entry<string, Value>> loader) {
		@lock.WriteLock().Lock();
		try {
			foreach (Map.Entry<string, Value> e in loader) {
				InsertImpl(e.GetKey(), e.GetValue());
			}
		}
		finally {
			@lock.WriteLock().Unlock();
		}
		return size.Get();
	}

	/// <summary>Delete entries</summary>
	/// <param name="delete">iterable providing keys of entries to be deleted</param>
	/// <returns>number of key-value pairs</returns>
	public virtual int Delete(Iterable<string> delete) {
		@lock.WriteLock().Lock();
		try {
			foreach (string s in delete) {
				Delete(s);
			}
		}
		finally {
			@lock.WriteLock().Unlock();
		}
		return size.Get();
	}

	/// <summary>Get the number of key value pairs in this trie</summary>
	/// <returns>number of key value pairs in this trie</returns>
	public virtual int Size() {
		return size.Get();
	}

	/// <summary>Get the value associated to a key or <c>null</c>.</summary>
	/// <param name="key">the key</param>
	/// <returns>the value associated to this key</returns>
	public virtual Value Get(string key) {
		TernarySearchTree.ValidateKey(key);
		@lock.ReadLock().Lock();
		try {
			TernarySearchTree.Node<Value> node = Get(root, key, 0);
			if (node == null) {
				return default;
			}
			return node.val;
		}
		finally {
			@lock.ReadLock().Unlock();
		}
	}

	/// <summary>Check whether this tree contains the given key.</summary>
	/// <param name="key">a key</param>
	/// <returns>whether this tree contains this key</returns>
	public virtual bool Contains(string key) {
		return Get(key) != null;
	}

	/// <summary>
	/// Insert a key-value pair. If the key already exists the old value is
	/// overwritten.
	/// </summary>
	/// <param name="key">the key</param>
	/// <param name="value">the value</param>
	/// <returns>number of key-value pairs after adding the entry</returns>
	public virtual int Insert(string key, Value value) {
		@lock.WriteLock().Lock();
		try {
			InsertImpl(key, value);
			return size.Get();
		}
		finally {
			@lock.WriteLock().Unlock();
		}
	}

	/// <summary>
	/// Insert map of key-value pairs. Values of existing keys are overwritten.
	/// Use this method to insert multiple key-value pairs.
	/// </summary>
	/// <param name="map">map of key-value pairs to insert</param>
	/// <returns>number of key-value pairs after adding entries</returns>
	public virtual int Insert(Map<string, Value> map) {
		@lock.WriteLock().Lock();
		try {
			foreach (Map.Entry<string, Value> e in map.EntrySet()) {
				InsertImpl(e.GetKey(), e.GetValue());
			}
			return size.Get();
		}
		finally {
			@lock.WriteLock().Unlock();
		}
	}

	internal void InsertImpl(string key, Value value) {
		TernarySearchTree.ValidateValue<Value>(value);
		if (!Contains(key)) {
			size.AddAndGet(1);
		}
		root = Insert(root, key, value, 0);
	}

	/// <summary>Delete a key-value pair. Does nothing if the key doesn't exist.</summary>
	/// <param name="key">the key</param>
	/// <returns>number of key-value pairs after the deletion</returns>
	public virtual int Delete(string key) {
		@lock.WriteLock().Lock();
		try {
			if (Contains(key)) {
				size.AddAndGet(-1);
				root = Insert(root, key, default, 0);
			}
			return size.Get();
		}
		finally {
			@lock.WriteLock().Unlock();
		}
	}

	/// <summary>Remove all key value pairs from this tree</summary>
	public virtual void Clear() {
		@lock.WriteLock().Lock();
		try {
			size.Set(0);
			root = null;
		}
		finally {
			@lock.WriteLock().Unlock();
		}
	}

	/// <summary>Find the key which is the longest prefix of the given query string.</summary>
	/// <param name="query">the query string</param>
	/// <returns>
	/// the key which is the longest prefix of the given query string or
	///         <c>null</c> if none exists.
	/// </returns>
	public virtual string KeyLongestPrefixOf(string query) {
		if (StringUtils.IsEmptyOrNull(query)) {
			return null;
		}
		@lock.ReadLock().Lock();
		try {
			int length = 0;
			TernarySearchTree.Node<Value> node = root;
			int i = 0;
			while (node != null && i < query.Length) {
				char c = query[i];
				if (node.c > c) {
					node = node.lo;
				}
				else if (node.c < c) {
					node = node.hi;
				}
				else {
					i++;
					if (node.HasValue()) {
						length = i;
					}
					node = node.eq;
				}
			}
			return query.SubstringTo(0, length);
		}
		finally {
			@lock.ReadLock().Unlock();
		}
	}

	/// <summary>Get all keys.</summary>
	/// <returns>all keys</returns>
	public virtual Iterable<string> GetKeys() {
		Queue<string> queue = new ArrayDeque<string>();
		@lock.ReadLock().Lock();
		try {
			FindKeysWithPrefix(root, new StringBuilder(), queue);
			return queue;
		}
		finally {
			@lock.ReadLock().Unlock();
		}
	}

	/// <summary>Get keys starting with given prefix</summary>
	/// <param name="prefix">key prefix</param>
	/// <returns>keys starting with given prefix</returns>
	public virtual Iterable<string> GetKeysWithPrefix(string prefix) {
		Queue<string> keys = new ArrayDeque<string>();
		if (prefix == null) {
			return keys;
		}
		if (prefix.IsEmpty()) {
			return GetKeys();
		}
		@lock.ReadLock().Lock();
		try {
			TernarySearchTree.ValidateKey(prefix);
			TernarySearchTree.Node<Value> node = Get(root, prefix, 0);
			if (node == null) {
				return keys;
			}
			if (node.HasValue()) {
				keys.Add(prefix);
			}
			FindKeysWithPrefix(node.eq, new StringBuilder(prefix), keys);
			return keys;
		}
		finally {
			@lock.ReadLock().Unlock();
		}
	}

	/// <summary>Get all entries.</summary>
	/// <returns>all entries</returns>
	public virtual Map<string, Value> GetAll() {
		Map<string, Value> entries = new HashMap<string, Value>();
		@lock.ReadLock().Lock();
		try {
			FindWithPrefix(root, new StringBuilder(), entries);
			return entries;
		}
		finally {
			@lock.ReadLock().Unlock();
		}
	}

	/// <summary>Get all values.</summary>
	/// <returns>all values</returns>
	public virtual List<Value> GetAllValues() {
		List<Value> values = new ArrayList<Value>();
		@lock.ReadLock().Lock();
		try {
			FindValuesWithPrefix(root, new StringBuilder(), values);
			return values;
		}
		finally {
			@lock.ReadLock().Unlock();
		}
	}

	/// <summary>Get all entries with given prefix</summary>
	/// <param name="prefix">key prefix</param>
	/// <returns>entries with given prefix</returns>
	public virtual Map<string, Value> GetWithPrefix(string prefix) {
		Map<string, Value> entries = new HashMap<string, Value>();
		if (prefix == null) {
			return entries;
		}
		if (prefix.IsEmpty()) {
			return GetAll();
		}
		@lock.ReadLock().Lock();
		try {
			TernarySearchTree.ValidateKey(prefix);
			TernarySearchTree.Node<Value> node = Get(root, prefix, 0);
			if (node == null) {
				return entries;
			}
			if (node.HasValue()) {
				entries.Put(prefix, node.val);
			}
			FindWithPrefix(node.eq, new StringBuilder(prefix), entries);
			return entries;
		}
		finally {
			@lock.ReadLock().Unlock();
		}
	}

	/// <summary>Get all values with given key prefix</summary>
	/// <param name="prefix">key prefix</param>
	/// <returns>entries with given prefix</returns>
	public virtual List<Value> GetValuesWithPrefix(string prefix) {
		List<Value> values = new ArrayList<Value>();
		if (prefix == null) {
			return values;
		}
		if (prefix.IsEmpty()) {
			return GetAllValues();
		}
		@lock.ReadLock().Lock();
		try {
			TernarySearchTree.ValidateKey(prefix);
			TernarySearchTree.Node<Value> node = Get(root, prefix, 0);
			if (node == null) {
				return values;
			}
			if (node.HasValue()) {
				values.Add(node.val);
			}
			FindValuesWithPrefix(node.eq, new StringBuilder(prefix), values);
			return values;
		}
		finally {
			@lock.ReadLock().Unlock();
		}
	}

	/// <summary>Get keys matching given pattern using '?' as wildcard character.</summary>
	/// <param name="pattern">search pattern</param>
	/// <returns>keys matching given pattern.</returns>
	public virtual Iterable<string> GetKeysMatching(string pattern) {
		Queue<string> keys = new ArrayDeque<string>();
		@lock.ReadLock().Lock();
		try {
			FindKeysWithPrefix(root, new StringBuilder(), 0, pattern, keys);
			return keys;
		}
		finally {
			@lock.ReadLock().Unlock();
		}
	}

	internal TernarySearchTree.Node<Value> Get(TernarySearchTree.Node<Value> node, string key, int depth) {
		if (node == null) {
			return null;
		}
		char c = key[depth];
		if (node.c > c) {
			return Get(node.lo, key, depth);
		}
		else if (node.c < c) {
			return Get(node.hi, key, depth);
		}
		else if (depth < key.Length - 1) {
			return Get(node.eq, key, depth + 1);
		}
		else {
			return node;
		}
	}

	internal TernarySearchTree.Node<Value> Insert(TernarySearchTree.Node<Value> node, string key, Value val, int depth) {
		char c = key[depth];
		if (node == null) {
			node = new TernarySearchTree.Node<Value>(c);
		}
		if (node.c > c) {
			node.lo = Insert(node.lo, key, val, depth);
		}
		else if (node.c < c) {
			node.hi = Insert(node.hi, key, val, depth);
		}
		else if (depth < key.Length - 1) {
			node.eq = Insert(node.eq, key, val, depth + 1);
		}
		else {
			node.val = val;
		}
		return node;
	}

	internal void FindKeysWithPrefix(TernarySearchTree.Node<Value> node, StringBuilder prefix, Queue<string> keys) {
		if (node == null) {
			return;
		}
		FindKeysWithPrefix(node.lo, prefix, keys);
		if (node.HasValue()) {
			keys.Add(prefix.ToString() + node.c);
		}
		FindKeysWithPrefix(node.eq, prefix.Append(node.c), keys);
		prefix.DeleteCharAt(prefix.Length() - 1);
		FindKeysWithPrefix(node.hi, prefix, keys);
	}

	internal void FindWithPrefix(TernarySearchTree.Node<Value> node, StringBuilder prefix, Map<string, Value> entries) {
		if (node == null) {
			return;
		}
		FindWithPrefix(node.lo, prefix, entries);
		if (node.HasValue()) {
			entries.Put(prefix.ToString() + node.c, node.val);
		}
		FindWithPrefix(node.eq, prefix.Append(node.c), entries);
		prefix.DeleteCharAt(prefix.Length() - 1);
		FindWithPrefix(node.hi, prefix, entries);
	}

	internal void FindValuesWithPrefix(TernarySearchTree.Node<Value> node, StringBuilder prefix, List<Value> values) {
		if (node == null) {
			return;
		}
		FindValuesWithPrefix(node.lo, prefix, values);
		if (node.HasValue()) {
			values.Add(node.val);
		}
		FindValuesWithPrefix(node.eq, prefix.Append(node.c), values);
		prefix.DeleteCharAt(prefix.Length() - 1);
		FindValuesWithPrefix(node.hi, prefix, values);
	}

	internal void FindKeysWithPrefix(TernarySearchTree.Node<Value> node, StringBuilder prefix, int i, string pattern, Queue<string> keys) {
		if (node == null || StringUtils.IsEmptyOrNull(pattern)) {
			return;
		}
		char c = pattern[i];
		if (c == TernarySearchTree.Wildcard || node.c > c) {
			FindKeysWithPrefix(node.lo, prefix, i, pattern, keys);
		}
		if (c == TernarySearchTree.Wildcard || node.c == c) {
			if (i == pattern.Length - 1 && node.HasValue()) {
				keys.Add(prefix.ToString() + node.c);
			}
			if (i < pattern.Length - 1) {
				FindKeysWithPrefix(node.eq, prefix.Append(node.c), i + 1, pattern, keys);
				prefix.DeleteCharAt(prefix.Length() - 1);
			}
		}
		if (c == TernarySearchTree.Wildcard || node.c < c) {
			FindKeysWithPrefix(node.hi, prefix, i, pattern, keys);
		}
	}
}

public static class TernarySearchTree {
	[Sharpen.JavaName("WILDCARD")] internal const char Wildcard = '?';

	internal class Node<Value> {
		internal readonly char c;

		internal TernarySearchTree.Node<Value> lo;

		internal TernarySearchTree.Node<Value> eq;

		internal TernarySearchTree.Node<Value> hi;

		internal Value val;

		internal Node(char c) {
			this.c = c;
		}

		internal virtual bool HasValue() {
			return val != null;
		}
	}

	/// <summary>Loader to load key-value pairs to be cached in the tree</summary>
	/// <typeparam name="Value">type of values</typeparam>
	[Sharpen.JavaName("Loader")]
	public interface ILoader<Value> {
		/// <summary>Load map of all key value pairs</summary>
		/// <returns>map of all key value pairs to cache in the tree</returns>
		Map<string, Value> LoadAll();
	}

	public sealed class LoaderLambda<Value>(System.Func<Map<string, Value>> body) : ILoader<Value> {
		public Map<string, Value> LoadAll() {
			return body();
		}
	}

	internal static void ValidateKey(string key) {
		if (StringUtils.IsEmptyOrNull(key)) {
			throw new System.ArgumentException(JGitText.Get().illegalTernarySearchTreeKey);
		}
	}

	internal static void ValidateValue<V>(V value) {
		if (value == null) {
			throw new System.ArgumentException(JGitText.Get().illegalTernarySearchTreeValue);
		}
	}
}
