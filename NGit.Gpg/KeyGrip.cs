using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.X9;
using Org.BouncyCastle.Bcpg;
using Org.BouncyCastle.Bcpg.OpenPgp;
using Org.BouncyCastle.Crypto.EC;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Math.EC;

namespace NGit.Gpg.Bc;

/// <summary>The digest of a public key that libgcrypt makes, and after which GnuPG names the file of the private one.</summary>
static class KeyGrip
{
	static readonly byte[] p25519 = Convert.FromHexString("7FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFED");
	static readonly byte[] n25519 = Convert.FromHexString("1000000000000000000000000000000014DEF9DEA2F79CD65812631A5CF5D3ED");

	public static bool IsEd25519(DerObjectIdentifier curve) => curve.Id is "1.3.6.1.4.1.11591.15.1" or "1.3.101.112";
	static bool IsCurve25519(DerObjectIdentifier curve) => curve.Id is "1.3.6.1.4.1.3029.1.5.1" or "1.3.101.110";

	public static byte[] Of(PgpPublicKey key)
	{
		using var grip = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
		switch (key.PublicKeyPacket.Key) {
			case RsaPublicBcpgKey rsa:
				grip.AppendData(rsa.Modulus.ToByteArray()); // With a zero before a high bit.
				break;
			case DsaPublicBcpgKey dsa:
				Add(grip, 'p', dsa.P.ToByteArray());
				Add(grip, 'q', dsa.Q.ToByteArray());
				Add(grip, 'g', dsa.G.ToByteArray());
				Add(grip, 'y', dsa.Y.ToByteArray());
				break;
			case ElGamalPublicBcpgKey elGamal:
				Add(grip, 'p', elGamal.P.ToByteArray());
				Add(grip, 'g', elGamal.G.ToByteArray());
				Add(grip, 'y', elGamal.Y.ToByteArray());
				break;
			case ECPublicBcpgKey curve when IsEd25519(curve.CurveOid):
				Add(grip, 'p', p25519);
				Add(grip, 'a', [1]);
				Add(grip, 'b', Convert.FromHexString("2DFC9311D490018C7338BF8688861767FF8FF5B2BEBE27548A14B235ECA6874A"));
				Add(grip, 'g', Convert.FromHexString("04216936D3CD6E53FEC0A4E231FDD6DC5C692CC7609525A7B2C9562D608F25D51A6666666666666666666666666666666666666666666666666666666666666658"));
				Add(grip, 'n', n25519);
				Add(grip, 'q', PointOf25519(curve.EncodedPoint));
				break;
			case ECPublicBcpgKey curve when IsCurve25519(curve.CurveOid):
				Add(grip, 'p', p25519);
				Add(grip, 'a', [1, 0xDB, 0x41]); // (A - 2) / 4
				Add(grip, 'b', [1]);
				// libgcrypt keeps the old y, from before the erratum to RFC 7748.
				Add(grip, 'g', Convert.FromHexString("04000000000000000000000000000000000000000000000000000000000000000920AE19A1B8A086B4E01EDD2C7748D14C923D4D7E6D7C61B229E9C5A27ECED3D9"));
				Add(grip, 'n', n25519);
				Add(grip, 'q', PointOf25519(curve.EncodedPoint));
				break;
			case ECPublicBcpgKey curve:
				X9ECParameters values = CustomNamedCurves.GetByOid(curve.CurveOid) ?? ECNamedCurveTable.GetByOid(curve.CurveOid);
				if (values == null || !ECAlgorithms.IsFpField(values.Curve.Field))
					throw new PgpException($"Unknown curve {curve.CurveOid.Id}");
				Add(grip, 'p', values.Curve.Field.Characteristic.ToByteArrayUnsigned());
				Add(grip, 'a', values.Curve.A.ToBigInteger().ToByteArrayUnsigned());
				Add(grip, 'b', values.Curve.B.ToBigInteger().ToByteArrayUnsigned());
				Add(grip, 'g', values.G.GetEncoded(compressed: false));
				Add(grip, 'n', values.N.ToByteArrayUnsigned());
				Add(grip, 'q', curve.EncodedPoint.ToByteArrayUnsigned());
				break;
			default:
				throw new PgpException($"Unknown key type {(int)key.Algorithm}");
		}
		return grip.GetHashAndReset();
	}

	static void Add(IncrementalHash grip, char name, byte[] value)
	{
		grip.AppendData(Encoding.ASCII.GetBytes(string.Create(CultureInfo.InvariantCulture, $"(1:{name}{value.Length}:")));
		grip.AppendData(value);
		grip.AppendData(")"u8);
	}

	/// <summary>Without 0x40, which says that the point is compressed, and as libgcrypt without zeros before it.</summary>
	static byte[] PointOf25519(BigInteger encoded)
	{
		byte[] point = encoded.ToByteArrayUnsigned();
		if (point is not [0x40, ..] || point.Length != 33)
			throw new PgpException("The Ed25519 or Curve25519 key is not valid");
		return [.. point.Skip(1).SkipWhile(b => b == 0)];
	}
}
