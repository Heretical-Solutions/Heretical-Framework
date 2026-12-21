using System;
using System.IO;
using System.Text;

namespace HereticalSolutions.MeshGeneration.IO
{
	/// <summary>
	/// Hand-rolled mesh writers with no native dependency. Used when the
	/// assimp native binary is unavailable (AOT/IL2CPP, missing natives) or
	/// explicitly requested. OBJ (text), STL (binary + ascii), PLY.
	/// </summary>
	public static class FallbackMeshWriters
	{
		public static void WriteObj(MeshData mesh, string path)
		{
			var sb = new StringBuilder();

			sb.AppendLine("# Heretical MeshGeneration OBJ");

			foreach (var v in mesh.Vertices)
			{
				sb.AppendLine(FormattableString.Invariant(
					$"v {v.X} {v.Y} {v.Z}"));
			}

			if (mesh.Normals != null)
			{
				foreach (var n in mesh.Normals)
				{
					sb.AppendLine(FormattableString.Invariant(
						$"vn {n.X} {n.Y} {n.Z}"));
				}
			}

			if (mesh.UV != null)
			{
				foreach (var uv in mesh.UV)
				{
					sb.AppendLine(FormattableString.Invariant(
						$"vt {uv.X} {uv.Y}"));
				}
			}

			bool hasNormals = mesh.Normals != null;
			bool hasUV = mesh.UV != null;

			for (int i = 0; i < mesh.Indices.Length; i += 3)
			{
				// OBJ is 1-indexed.
				int a = mesh.Indices[i] + 1;
				int b = mesh.Indices[i + 1] + 1;
				int c = mesh.Indices[i + 2] + 1;

				if (hasNormals && hasUV)
				{
					sb.AppendLine(FormattableString.Invariant(
						$"f {a}/{a}/{a} {b}/{b}/{b} {c}/{c}/{c}"));
				}
				else if (hasNormals)
				{
					sb.AppendLine(FormattableString.Invariant(
						$"f {a}//{a} {b}//{b} {c}//{c}"));
				}
				else if (hasUV)
				{
					sb.AppendLine(FormattableString.Invariant(
						$"f {a}/{a} {b}/{b} {c}/{c}"));
				}
				else
				{
					sb.AppendLine(FormattableString.Invariant(
						$"f {a} {b} {c}"));
				}
			}

			File.WriteAllText(path, sb.ToString());
		}

		public static void WriteStlBinary(MeshData mesh, string path)
		{
			using var stream = new FileStream(path, FileMode.Create);
			using var writer = new BinaryWriter(stream);

			// 80-byte header.
			writer.Write(new byte[80]);

			// Triangle count.
			writer.Write((uint)mesh.TriangleCount);

			for (int i = 0; i < mesh.Indices.Length; i += 3)
			{
				var a = mesh.Vertices[mesh.Indices[i]];
				var b = mesh.Vertices[mesh.Indices[i + 1]];
				var c = mesh.Vertices[mesh.Indices[i + 2]];

				// Face normal.
				var ab = b - a;
				var ac = c - a;
				var normal = System.Numerics.Vector3.Normalize(
					System.Numerics.Vector3.Cross(ab, ac));

				writer.Write(normal.X);
				writer.Write(normal.Y);
				writer.Write(normal.Z);

				writer.Write(a.X); writer.Write(a.Y); writer.Write(a.Z);
				writer.Write(b.X); writer.Write(b.Y); writer.Write(b.Z);
				writer.Write(c.X); writer.Write(c.Y); writer.Write(c.Z);

				writer.Write((ushort)0); // attribute byte count
			}
		}

		public static void WriteStlAscii(MeshData mesh, string path)
		{
			var sb = new StringBuilder();

			sb.AppendLine("solid mesh");

			for (int i = 0; i < mesh.Indices.Length; i += 3)
			{
				var a = mesh.Vertices[mesh.Indices[i]];
				var b = mesh.Vertices[mesh.Indices[i + 1]];
				var c = mesh.Vertices[mesh.Indices[i + 2]];

				var normal = System.Numerics.Vector3.Normalize(
					System.Numerics.Vector3.Cross(b - a, c - a));

				sb.AppendLine(FormattableString.Invariant(
					$"facet normal {normal.X} {normal.Y} {normal.Z}"));
				sb.AppendLine("  outer loop");
				sb.AppendLine(FormattableString.Invariant($"    vertex {a.X} {a.Y} {a.Z}"));
				sb.AppendLine(FormattableString.Invariant($"    vertex {b.X} {b.Y} {b.Z}"));
				sb.AppendLine(FormattableString.Invariant($"    vertex {c.X} {c.Y} {c.Z}"));
				sb.AppendLine("  endloop");
				sb.AppendLine("endfacet");
			}

			sb.AppendLine("endsolid mesh");

			File.WriteAllText(path, sb.ToString());
		}

		public static void WritePly(MeshData mesh, string path)
		{
			var sb = new StringBuilder();

			sb.AppendLine("ply");
			sb.AppendLine("format ascii 1.0");
			sb.AppendLine(FormattableString.Invariant(
				$"element vertex {mesh.VertexCount}"));
			sb.AppendLine("property float x");
			sb.AppendLine("property float y");
			sb.AppendLine("property float z");
			sb.AppendLine(FormattableString.Invariant(
				$"element face {mesh.TriangleCount}"));
			sb.AppendLine("property list uchar int vertex_indices");
			sb.AppendLine("end_header");

			foreach (var v in mesh.Vertices)
			{
				sb.AppendLine(FormattableString.Invariant(
					$"{v.X} {v.Y} {v.Z}"));
			}

			for (int i = 0; i < mesh.Indices.Length; i += 3)
			{
				sb.AppendLine(FormattableString.Invariant(
					$"3 {mesh.Indices[i]} {mesh.Indices[i + 1]} {mesh.Indices[i + 2]}"));
			}

			File.WriteAllText(path, sb.ToString());
		}
	}
}
