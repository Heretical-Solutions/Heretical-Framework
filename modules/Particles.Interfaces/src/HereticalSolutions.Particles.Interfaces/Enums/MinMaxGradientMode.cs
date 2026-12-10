namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Evaluation mode of a <see cref="MinMaxGradient"/>: how a color is produced.
	/// </summary>
	public enum MinMaxGradientMode
	{
		/// <summary>A single constant color.</summary>
		Color,

		/// <summary>A color sampled from a gradient over normalized lifetime.</summary>
		Gradient,

		/// <summary>A constant chosen uniformly at random between two colors.</summary>
		RandomBetweenColors,

		/// <summary>A color sampled between two gradients over normalized lifetime.</summary>
		RandomBetweenGradients,

		/// <summary>A color chosen uniformly at random from the gradient's keys.</summary>
		RandomColor,
	}
}
