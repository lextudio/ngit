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

/*
 * A ternary search tree with String keys and generic values.
 *
 * TernarySearchTree is a type of trie (sometimes called a prefix tree) where
 * nodes are arranged in a manner similar to a binary search tree, but with up
 * to three children rather than the binary tree's limit of two. Like other
 * prefix trees, a ternary search tree can be used as an associative map
 * structure with the ability for incremental string search. However, ternary
 * search trees are more space efficient compared to standard prefix trees, at
 * the cost of speed.
 *
 * Keys must not be null or empty. Values cannot be null.
 *
 * This class is thread safe.
 *
 * @param <Value>
 *            type of values in this tree
 * @since 6.5
 */
public class TernarySearchTree<Value> {
	internal readonly ReadWriteLock @lock;

	internal readonly AtomicInteger size = new AtomicInteger(0);

	internal TernarySearchTree.Node<Value> root;

	/*
	 * Construct a new ternary search tree
	 */
	public TernarySearchTree() {
		@lock = new ReentrantReadWriteLock();
	}

	/*
	 * Get the lock guarding read and write access to the cache.
	 *
	 * @return lock guarding read and write access to the cache
	 */
	public virtual ReadWriteLock GetLock() {
		return @lock;
	}

	/*
	 * Replace the tree with a new tree containing all entries provided by an
	 * iterable
	 *
	 * @param loader
	 *            iterable providing key-value pairs to load
	 * @return number of key-value pairs after replacing finished
	 */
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

	/*
	 * Reload the tree entries provided by loader
	 *
	 * @param loader
	 *            iterable providing key-value pairs to load
	 * @return number of key-value pairs
	 */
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

	/*
	 * Delete entries
	 *
	 * @param delete
	 *            iterable providing keys of entries to be deleted
	 * @return number of key-value pairs
	 */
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

	/*
	 * Get the number of key value pairs in this trie
	 *
	 * @return number of key value pairs in this trie
	 */
	public virtual int Size() {
		return size.Get();
	}

	/*
	 * Get the value associated to a key or {@code null}.
	 *
	 * @param key
	 *            the key
	 * @return the value associated to this key
	 */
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

	/*
	 * Check whether this tree contains the given key.
	 *
	 * @param key
	 *            a key
	 * @return whether this tree contains this key
	 */
	public virtual bool Contains(string key) {
		return Get(key) != null;
	}

	/*
	 * Insert a key-value pair. If the key already exists the old value is
	 * overwritten.
	 *
	 * @param key
	 *            the key
	 * @param value
	 *            the value
	 * @return number of key-value pairs after adding the entry
	 */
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

	/*
	 * Insert map of key-value pairs. Values of existing keys are overwritten.
	 * Use this method to insert multiple key-value pairs.
	 *
	 * @param map
	 *            map of key-value pairs to insert
	 * @return number of key-value pairs after adding entries
	 */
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

	/*
	 * Delete a key-value pair. Does nothing if the key doesn't exist.
	 *
	 * @param key
	 *            the key
	 * @return number of key-value pairs after the deletion
	 */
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

	/*
	 * Remove all key value pairs from this tree
	 */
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

	/*
	 * Find the key which is the longest prefix of the given query string.
	 *
	 * @param query
	 *            the query string
	 * @return the key which is the longest prefix of the given query string or
	 *         {@code null} if none exists.
	 */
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

	/*
	 * Get all keys.
	 *
	 * @return all keys
	 */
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

	/*
	 * Get keys starting with given prefix
	 *
	 * @param prefix
	 *            key prefix
	 * @return keys starting with given prefix
	 */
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

	/*
	 * Get all entries.
	 *
	 * @return all entries
	 */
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

	/*
	 * Get all values.
	 *
	 * @return all values
	 */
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

	/*
	 * Get all entries with given prefix
	 *
	 * @param prefix
	 *            key prefix
	 * @return entries with given prefix
	 */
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

	/*
	 * Get all values with given key prefix
	 *
	 * @param prefix
	 *            key prefix
	 * @return entries with given prefix
	 */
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

	/*
	 * Get keys matching given pattern using '?' as wildcard character.
	 *
	 * @param pattern
	 *            search pattern
	 * @return keys matching given pattern.
	 */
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
		if (c == TernarySearchTree.WILDCARD || node.c > c) {
			FindKeysWithPrefix(node.lo, prefix, i, pattern, keys);
		}
		if (c == TernarySearchTree.WILDCARD || node.c == c) {
			if (i == pattern.Length - 1 && node.HasValue()) {
				keys.Add(prefix.ToString() + node.c);
			}
			if (i < pattern.Length - 1) {
				FindKeysWithPrefix(node.eq, prefix.Append(node.c), i + 1, pattern, keys);
				prefix.DeleteCharAt(prefix.Length() - 1);
			}
		}
		if (c == TernarySearchTree.WILDCARD || node.c < c) {
			FindKeysWithPrefix(node.hi, prefix, i, pattern, keys);
		}
	}
}

public static class TernarySearchTree {
	internal const char WILDCARD = '?';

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

	/*
	 * Loader to load key-value pairs to be cached in the tree
	 *
	 * @param <Value>
	 *            type of values
	 */
	public interface Loader<Value> {
		/*
		 * Load map of all key value pairs
		 *
		 * @return map of all key value pairs to cache in the tree
		 */
		Map<string, Value> LoadAll();
	}

	public sealed class LoaderLambda<Value>(System.Func<Map<string, Value>> body) : Loader<Value> {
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
