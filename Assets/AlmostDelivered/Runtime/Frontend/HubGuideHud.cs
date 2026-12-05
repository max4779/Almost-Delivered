using UnityEngine;
using UnityEngine.UI;

namespace AlmostDelivered.Frontend
{
    public sealed class HubGuideHud : MonoBehaviour
    {
        [SerializeField] private HubWeaponStation weaponStation;
        [SerializeField] private HubDeploymentGate deploymentGate;
        [SerializeField] private HubAreaStation traitStation;
        [SerializeField] private HubAreaStation missionTerminal;
        [SerializeField] private Text interactionHint;
        [SerializeField] private Text currentWeapon;

        public void Configure(HubWeaponStation station, HubDeploymentGate gate, Text hint, Text weapon,
            HubAreaStation traits = null, HubAreaStation terminal = null)
        {
            weaponStation = station;
            deploymentGate = gate;
            interactionHint = hint;
            currentWeapon = weapon;
            traitStation = traits;
            missionTerminal = terminal;
            Refresh();
        }

        private void Update() => Refresh();

        public void Refresh()
        {
            if (currentWeapon != null)
                currentWeapon.text = "현재 무기  ·  " + PlayerWeaponLoadout.DisplayName(PlayerWeaponLoadout.Selected);
            if (interactionHint == null) return;
            var departure = HubDepartureFlow.Instance;
            var cosmetics = HubCosmeticStation.Instance;
            if (weaponStation != null && weaponStation.IsMenuOpen)
                interactionHint.text = "무기 또는 캐릭터 특성을 선택하세요  ·  ESC 닫기";
            else if (cosmetics != null && cosmetics.IsMenuOpen)
                interactionHint.text = "색과 무늬를 선택하세요  ·  ESC 닫기";
            else if (traitStation != null && traitStation.IsMenuOpen)
                interactionHint.text = "화물 출격 장비를 준비하세요  ·  ESC 닫기";
            else if (missionTerminal != null && missionTerminal.IsMenuOpen)
                interactionHint.text = "미션 카드를 선택하세요  ·  ESC 닫기";
            else if (weaponStation != null && weaponStation.CanSelect)
                interactionHint.text = "E  장비 보관소 열기";
            else if (traitStation != null && traitStation.CanInteract)
                interactionHint.text = "E  전투 준비실에서 출격 장비 준비";
            else if (missionTerminal != null && missionTerminal.CanInteract)
                interactionHint.text = "E  작전 단말기에서 미션 선택";
            else if (cosmetics != null && cosmetics.CanInteract)
                interactionHint.text = "E  외형 정비실에서 캐릭터와 화물 외형 변경";
            else if (departure != null && departure.IsAtReadyButton)
                interactionHint.text = departure.SelectedMissionId == 0
                    ? "먼저 작전 단말기에서 미션을 선택하세요"
                    : $"E  출격 준비 / 취소  ·  {departure.ReadyCount}/{departure.PartySize}명 준비";
            else if (deploymentGate != null && deploymentGate.CanLaunch)
                interactionHint.text = "텔레포트에 진입하면 출발합니다";
            else
                interactionHint.text = $"WASD 이동  ·  {PlayerInputBindings.DisplayName(PlayerAction.Sprint)} 달리기  ·  " +
                    $"{PlayerInputBindings.DisplayName(PlayerAction.Roll)} 구르기  ·  좌클릭 공격  ·  R 장전";
        }
    }
}
