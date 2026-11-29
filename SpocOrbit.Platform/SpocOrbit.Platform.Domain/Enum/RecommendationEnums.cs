namespace SpocOrbit.Platform.Domain.Enum;

/// <summary>BE-ON-011: kind of page optimization a recommendation proposes (the UI treats title and meta description as one type). Persisted as its name.</summary>
public enum RecommendationType { TitleMeta, HeadingOutline, ContentBrief, FaqIdeas, InternalLinks, Other }

/// <summary>BE-ON-011: review lifecycle of a recommendation. Approval only changes this state; nothing on the live website is ever changed.</summary>
public enum RecommendationStatus { Pending, InReview, Approved, Dismissed, Completed }

/// <summary>BE-ON-011: where the recommendation content came from. Clients may never create <see cref="Rule"/> records; the server decides the source.</summary>
public enum RecommendationSource { Rule, Ai, RuleAndAi, Manual }

/// <summary>BE-ON-011: recommendation priority, derived from finding severity for rule-based records.</summary>
public enum RecommendationPriority { Low, Medium, High }

/// <summary>BE-ON-011: origin of one saved version of a recommendation.</summary>
public enum RecommendationChangeSource { Rule, Ai, Manual }

/// <summary>BE-ON-011: AI drafting task. <see cref="Explain"/> is used for the explain-a-recommendation call.</summary>
public enum AiGenerationType { TitleMeta, HeadingOutline, ContentBrief, FaqIdeas, InternalLinks, CustomPrompt, Explain }
