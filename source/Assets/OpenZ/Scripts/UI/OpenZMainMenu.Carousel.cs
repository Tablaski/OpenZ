using UnityEngine;

namespace OpenZ
{
    // Compatibility surface for older checks. The campaign shows four mission
    // positions at once and switches worlds directly instead of scrolling a strip.
    public partial class OpenZMainMenu
    {
        public bool ProofCarouselOn => false;
        public int ProofCarouselFirst => 0;
        public float ProofCarouselScroll => 0;
        public RectTransform ProofCarouselArrow(int dir) => null;
        public bool ProofCardShown(int i)
        {
            var r=ProofCard(i);
            return r && r.gameObject.activeInHierarchy && deck.Can(i);
        }
    }
}
