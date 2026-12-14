using AkashaScanner.Core.BaseTypes.Data;

namespace AkashaScanner.Core
{
    public class WeaponOutput : List<Weapon> { }
    public class ArtifactOutput : List<Artifact> { }
    public class CharacterOutput : List<Character> { }
    public class MaterialOutput : List<Material> { }
    public class AchievementOutput : Dictionary<int, int> { }
}
