namespace DaraletPlayer.Ui {
    /// <summary>A skill as the client itself has it (ClientSkills.Read), which is what the game's own panel shows.</summary>
    internal sealed class ClientSkill {
        /// <summary>How far it's trained, numbered as SkillStanding.</summary>
        public int Training;

        /// <summary>The XP spent on it.</summary>
        public long Spent;

        /// <summary>Its value now, buffs and all, and without them.</summary>
        public int Value;
        public int Base;
    }
}
