package com.googlecode.javaewah;
public final class EWAHCompressedBitmap implements Cloneable, Iterable<Integer> {
	public static final int WORD_IN_BITS = 64;
	public EWAHCompressedBitmap() { }
	public EWAHCompressedBitmap(int bufferSizeInWords) { }
	public EWAHCompressedBitmap(java.nio.ByteBuffer buffer) { }
	public native void addWord(long word);
	public native void addWord(long word, int bitsThatMatter);
	public native void addStreamOfEmptyWords(boolean v, long number);
	public native int sizeInBits();
	public native int sizeInBytes();
	public native int cardinality();
	public native void trim();
	public native boolean get(int i);
	public native boolean set(int i);
	public native EWAHCompressedBitmap or(EWAHCompressedBitmap a);
	public native EWAHCompressedBitmap and(EWAHCompressedBitmap a);
	public native EWAHCompressedBitmap andNot(EWAHCompressedBitmap a);
	public native EWAHCompressedBitmap xor(EWAHCompressedBitmap a);
	public native IntIterator intIterator();
	public native java.util.Iterator<Integer> iterator();
	public native void serialize(java.io.DataOutput out) throws java.io.IOException;
	public native void deserialize(java.io.DataInput in) throws java.io.IOException;
	public native EWAHCompressedBitmap clone();
 public static EWAHCompressedBitmap bitmapOf(int... all) { return null; }
}
