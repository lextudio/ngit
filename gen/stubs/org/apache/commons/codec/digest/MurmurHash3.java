package org.apache.commons.codec.digest;
public final class MurmurHash3 {
	public static native int hash32x86(byte[] data, int offset, int length, int seed);
}
