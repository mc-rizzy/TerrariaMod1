using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.UI.Elements;
using Terraria.UI;
using Terrarians.Common.AI;
using Terrarians.Content.NPCs;

namespace Terrarians.Common.UI.Pages
{
	public class TalkPage : ITerrarianInteraction
	{
		public string Title => "Talk";
		public bool IsAvailable(Terrarian npc, Player player) => true;

		static string Line(Terrarian n)
		{
			string[] lines = n.Lifestyle switch
			{
				Lifestyle.Melee => new[] { "Nothing clears the head like a good scrap.", "I patrol at dusk. Things get lively." },
				Lifestyle.Magic => new[] { "I've been reading the stars. They're being unusually vague.", "Mana and patience, friend." },
				Lifestyle.Ranger => new[] { "Steady hands, steady breath.", "I like a long view." },
				Lifestyle.Summoner => new[] { "Never alone, you know. Not really.", "Some friends don't need a door." },
				Lifestyle.Builder => new[] { "A house is just a promise with a roof.", "Measure twice, hammer once." },
				Lifestyle.Miner => new[] { "The deeper you go, the quieter it gets.", "Ore never lies." },
				Lifestyle.Angler => new[] { "You can't rush a bite.", "Quiet water, quiet mind." },
				Lifestyle.Herbalist => new[] { "Half of what grows here is medicine.", "Mind the flowers." },
				Lifestyle.Explorer => new[] { "Over that hill is another hill. Wonderful.", "I never stay anywhere long." },
				Lifestyle.Gardener => new[] { "Everything grows if you let it.", "I talk to my saplings." },
				_ => new[] { "Looking to trade? Always.", "Coin keeps the world turning." },
			};
			string s = lines[Main.rand.Next(lines.Length)];
			if (n.Profession == Profession.WoodFarmer) s += " (I farm trees. Somebody has to put them back.)";
			else if (n.Stewardship < 0.3f) s += " (Trees? They grow back. Eventually.)";
			return s;
		}

		static string Directions(Terrarian n, ResourceKind kind, string what)
		{
			if (!n.Mind.Memory.Regions.TryBest(kind, n.NPC.Center, out Point r)) return $"I haven't seen any {what} lately.";
			Vector2 d = RegionMemory.CenterOf(r) - n.NPC.Center;
			int dx = (int)Math.Round(Math.Abs(d.X) / 16f / 25f) * 25, dy = (int)Math.Round(Math.Abs(d.Y) / 16f / 25f) * 25;
			string h = dx < 25 ? "right around here" : $"about {dx} tiles to the {(d.X < 0 ? "west" : "east")}";
			string v = dy < 25 ? "" : $", and {dy} tiles {(d.Y < 0 ? "up" : "down")}";
			return $"I remember {what} {h}{v}. Don't hold me to it - it's been a while.";
		}

		public void Build(UIElement container, Terrarian npc, Player player)
		{
			UIText reply = UIHelpers.Text(container, $"{npc.NPC.GivenName} waits for you to speak.", 4f, 4f);

			UIHelpers.Button(container, "Chat", 4f, 60f, 200f, () =>
			{
				reply.SetText(Line(npc));
				npc.PlayerAffinity = Math.Min(1f, npc.PlayerAffinity + 0.02f);
			});
			UIHelpers.Button(container, "Where are trees?", 4f, 100f, 200f, () => reply.SetText(Directions(npc, ResourceKind.Forest, "woods")));
			UIHelpers.Button(container, "Where is ore?", 4f, 140f, 200f, () => reply.SetText(Directions(npc, ResourceKind.Ore, "ore")));
			UIHelpers.Button(container, "Where is water?", 4f, 180f, 200f, () => reply.SetText(Directions(npc, ResourceKind.Water, "water")));
			UIHelpers.Button(container, "About your home", 4f, 220f, 200f, () => reply.SetText(npc.HasHome
				? $"I live in a {npc.HouseStyle.ToString().ToLower()} home. It does the job."
				: "I'm still sorting that out. Give me time."));
		}
	}
}
