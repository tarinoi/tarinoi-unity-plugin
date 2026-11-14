namespace Tarinoi
{
    /// <summary>
    /// Where the core functions <c>CardVisited</c> and <c>CardVisitCount</c> read visit
    /// counts. <see cref="TarinoiRuntime"/> implements it; a game with its own save system
    /// can supply another.
    /// </summary>
    public interface IVisitCounts
    {
        /// <summary>How many times the flow has left the card with this document id.</summary>
        int GetVisitCount(string cardId);

        /// <summary>
        /// The document id of the card whose condition, call or line is being evaluated:
        /// the card <c>Card.CurrentContextCard</c> names.
        /// </summary>
        string ContextCardId { get; }
    }
}
