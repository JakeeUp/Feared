namespace Brawler.Combat
{
    /// <summary>How well a timed press landed in its window.</summary>
    public enum TimingGrade
    {
        /// <summary>Outside the window, or no press.</summary>
        Miss,

        /// <summary>Inside the window.</summary>
        Good,

        /// <summary>At the heart of the window.</summary>
        Perfect,
    }
}
