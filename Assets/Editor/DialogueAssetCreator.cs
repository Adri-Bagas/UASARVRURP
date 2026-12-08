using System.IO;
using UnityEditor;
using UnityEngine;
using CozyValley.Dialogue;

public class DialogueAssetCreator
{
    public static void Create()
    {
        string folder = "Assets/Data/Dialogue";
        if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

        // Entry 1: ContextualOverride (shop_counter)
        var e1 = ScriptableObject.CreateInstance<DialogueEntry>();
        e1.entryId = "override_shop_counter";
        e1.type = DialogueType.ContextualOverride;
        e1.priority = 10;
        e1.minHearts = 0;
        e1.maxHearts = 10;
        e1.requiredLocationId = "shop_counter";
        e1.pages = new DialogueLine[] {
            new DialogueLine { expression = Expression.Happy, text = "Welcome to my shop! What can I get for you today?" }
        };
        AssetDatabase.CreateAsset(e1, folder + "/Entry_Override_ShopCounter.asset");

        // Entry 2: FriendshipPool hearts 0-2
        var e2 = ScriptableObject.CreateInstance<DialogueEntry>();
        e2.entryId = "pool_low";
        e2.type = DialogueType.FriendshipPool;
        e2.priority = 0;
        e2.minHearts = 0;
        e2.maxHearts = 2;
        e2.pages = new DialogueLine[] {
            new DialogueLine { expression = Expression.Neutral, text = "Oh, hello there. Nice weather today." },
            new DialogueLine { expression = Expression.Neutral, text = "I'm still getting to know you, but it's nice to chat." }
        };
        AssetDatabase.CreateAsset(e2, folder + "/Entry_Pool_Low.asset");

        // Entry 3: FriendshipPool hearts 3-10
        var e3 = ScriptableObject.CreateInstance<DialogueEntry>();
        e3.entryId = "pool_high";
        e3.type = DialogueType.FriendshipPool;
        e3.priority = 0;
        e3.minHearts = 3;
        e3.maxHearts = 10;
        e3.pages = new DialogueLine[] {
            new DialogueLine { expression = Expression.Happy, text = "Hey friend! So glad you stopped by." },
            new DialogueLine { expression = Expression.Blush, text = "You always know how to make me smile." }
        };
        AssetDatabase.CreateAsset(e3, folder + "/Entry_Pool_High.asset");

        // NPCProfile
        var profile = ScriptableObject.CreateInstance<NPCProfile>();
        profile.npcId = "bram";
        profile.displayName = "Bram";
        profile.entries = new System.Collections.Generic.List<DialogueEntry> { e1, e2, e3 };
        AssetDatabase.CreateAsset(profile, folder + "/NPCProfile_Bram.asset");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("Created dialogue test assets in " + folder);
    }
}
