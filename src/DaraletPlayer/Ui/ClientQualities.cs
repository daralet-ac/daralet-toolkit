namespace DaraletPlayer.Ui {
    /// <summary>
    /// Your character's CACQualities, the client's own copy of your attributes, vitals and skills, which its panels show and
    /// the server's updates go into (0x558BC0). It's at +0x14C of your ACCWeenieObject
    /// (ClientObjMaintSystem::GetWeenieObject, 0x5583F0, static cdecl). Game thread only, once logged in.
    /// </summary>
    internal static class ClientQualities {
        private const int GetWeenieObject = 0x5583F0;
        private const int IdOffset = 0x8;
        private const int QualitiesOffset = 0x14C;

        /// <summary>The character's qualities, or null when there are none to read.</summary>
        public static unsafe void* Of(int character) {
            if (character == 0) {
                return null;
            }

            var weenie = ((delegate* unmanaged[Cdecl]<uint, byte*>)GetWeenieObject)(unchecked((uint)character));

            // the id checked, in case the object found isn't the one asked for
            return weenie == null || *(int*)(weenie + IdOffset) != character ? null : *(void**)(weenie + QualitiesOffset);
        }
    }
}
