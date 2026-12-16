using ModLoader.Framework;
using ModLoader.Framework.Attributes;
using UnityEngine;

namespace CheeseMods.Autoloader
{
    [ItemId("cheese.autoloader")]
    public class Main : VtolMod
    {
        private void Awake()
        {
            Debug.Log("Autoloader is ready! UP!");
        }

        public override void UnLoad()
        {
            Debug.Log("Autoloader is unloading its dependancies!");



            Debug.Log("Autoloader has unloaded its dependancies...");
        }
    }
}