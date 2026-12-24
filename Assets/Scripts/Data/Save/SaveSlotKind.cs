namespace EmberCrpg.Data.Save
{
    public enum SaveSlotKind
    {
        Manual = 0,
        Auto = 1,
        Quick = 2,
        /// <summary>The single slot_0.json of versions before named slots. Loadable, never written.</summary>
        Legacy = 3
    }
}
