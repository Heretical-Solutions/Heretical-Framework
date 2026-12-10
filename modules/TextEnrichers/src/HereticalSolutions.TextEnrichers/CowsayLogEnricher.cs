namespace HereticalSolutions.Logging.Enrichment
{
	/// <summary>
	/// Enricher that wraps the whole log message in a cowsay speech bubble,
	/// turning e.g.
	///
	/// [12:00:00.000] [INFO] Database connection established
	///
	/// into
	///
	///  ________________________________________
	/// &lt; [12:00:00.000] [INFO] Database connection &gt;
	/// &lt; established                          &gt;
	/// \________________________________________/
	///         \   ^__^
	///          \  (oo)\_______
	///             (__)\       )\/\
	///                 ||----w |
	///                 ||     ||
	///
	/// IMPORTANT — placement in the pipeline:
	/// The logging pipeline runs pipeline-wide enrichers while
	/// entry.Message is still empty (prefix accumulation phase) and appends the
	/// actual message afterwards. Placing this enricher in the main chain via
	/// ILoggerBuilder.WithEnricher() would therefore bubble only the prefixes.
	/// Use it as a BRANCH enricher instead:
	///
	/// <code>
	/// builder.Branch(branch => branch
	///     .WithEnricher(new CowsayLogEnricher(new Cowsay()))
	///     .WithSink(new ConsoleSink()));
	/// </code>
	///
	/// SinkWithEnrichers saves and restores entry.Message per branch, so the
	/// bubbled message never leaks into other branches or sinks.
	///
	/// Severity-aware appearances: register a cowsay per severity to have the
	/// image react to the log, e.g. "xx" eyes for errors:
	///
	/// <code>
	/// var deadCow = cow.Clone();
	/// deadCow.Eyes = "xx";
	/// enricher.SetAppearance(ESeverity.ERROR, deadCow);
	/// </code>
	/// </summary>
	public class CowsayLogEnricher
		: ILogEnricher
	{
		private readonly ICowsay defaultCowsay;

		private readonly ICowsay[] cowsayPerSeverity;

		/// <summary>
		/// Initializes a new instance of the <see cref="CowsayLogEnricher"/>
		/// class using the built-in cow.
		/// </summary>
		public CowsayLogEnricher()
			: this(new Cowsay())
		{
		}

		/// <summary>
		/// Initializes a new instance of the <see cref="CowsayLogEnricher"/>
		/// class.
		/// </summary>
		/// <param name="cowsay">
		/// The renderer used for every message. The instance is not cloned;
		/// pass <c>cowsay.Clone()</c> if the original stays in use elsewhere.
		/// </param>
		public CowsayLogEnricher(
			ICowsay cowsay)
		{
			defaultCowsay = cowsay;

			cowsayPerSeverity = new ICowsay[
				(int)ESeverity.FATAL + 1];
		}

		/// <summary>
		/// The renderer used when no severity-specific appearance matches.
		/// </summary>
		public ICowsay DefaultCowsay
		{
			get { return defaultCowsay; }
		}

		/// <summary>
		/// Registers a renderer used for messages of the given severity.
		/// Pass <c>null</c> to fall back to the default renderer for that
		/// severity.
		/// </summary>
		public CowsayLogEnricher SetAppearance(
			ESeverity severity,
			ICowsay cowsay)
		{
			cowsayPerSeverity[(int)severity] = cowsay;

			return this;
		}

		#region ILogEnricher

		public void Enrich(
			ILogEntry entry)
		{
			var cowsay = ResolveCowsay(entry);

			if (cowsay == null
				|| string.IsNullOrEmpty(entry.Message))
			{
				return;
			}

			// The rendered bubble ends with a trailing newline; sinks append
			// their own, so trim to keep the output flush.
			entry.Message = cowsay
				.Say(entry.Message)
				.TrimEnd('\r', '\n');
		}

		#endregion

		private ICowsay ResolveCowsay(
			ILogEntry entry)
		{
			var severityIndex = (int)entry.Severity;

			if (severityIndex >= 0
				&& severityIndex < cowsayPerSeverity.Length)
			{
				var severityCowsay = cowsayPerSeverity[severityIndex];

				if (severityCowsay != null)
				{
					return severityCowsay;
				}
			}

			return defaultCowsay;
		}
	}
}
