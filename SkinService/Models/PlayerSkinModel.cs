using Diz.Binding;
using EFT;
using EFT.InventoryLogic;

namespace SkinService.Models
{
    internal sealed class PlayerSkinModel
    {
        public readonly Profile Profile;

        public Player Player;

        public PlayerSkinModel(Profile profile)
        {
            Profile = profile;
        }

        public PlayerSkinModel(Player player) : this(player.Profile)
        {
            Player = player;
        }

        public PlayerBody PlayerBody => Player?.PlayerBody;

        public ProfileInfo InfoClass => Profile?.Info;

        public BodyCustomization Customization => Profile?.Customization;

        public string Nickname => Profile != null ? Profile.Nickname : string.Empty;

        public InventoryEquipment Equipment => Profile?.Inventory?.Equipment;

        public BindableState<Item> ItemInHands => Player?._itemInHands;

        public EPlayerSide Side => InfoClass != null ? InfoClass.Side : EPlayerSide.Savage;

        public int PlayerId => Player != null ? Player.PlayerId : 0;

        public EPointOfView PointOfView => Player != null ? Player.PointOfView : EPointOfView.ThirdPerson;
    }
}
