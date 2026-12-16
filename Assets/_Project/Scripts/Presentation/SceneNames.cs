namespace Game.Presentation
{
    /// <summary>Scene names as registered in Build Settings (Boot must stay first).</summary>
    public static class SceneNames
    {
        public const string Boot = "Boot";
        public const string MainMenu = "MainMenu";
        public const string DeckBuilder = "DeckBuilder";
        public const string ChapterSelect = "ChapterSelect";
        public const string Battle = "Battle";

        /// <summary>Build order. Index 0 is the scene the player starts in.</summary>
        public static readonly string[] BuildOrder = { Boot, MainMenu, DeckBuilder, ChapterSelect, Battle };
    }
}
