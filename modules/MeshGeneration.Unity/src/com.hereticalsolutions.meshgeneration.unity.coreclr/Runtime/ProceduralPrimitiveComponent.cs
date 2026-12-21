using UnityEngine;

namespace HereticalSolutions.MeshGeneration.Unity
{
	[AddComponentMenu("Heretical/Procedural/Primitive")]
	public class ProceduralPrimitiveComponent : ProceduralMeshComponent
	{
		[SerializeField]
		private EPrimitive _type = EPrimitive.Box;

		public EPrimitive Type
		{
			get => _type;
			set { _type = value; Regenerate(); }
		}

		protected override MeshData Generate()
		{
			return new MeshFactory().Generate(_type);
		}
	}
}
