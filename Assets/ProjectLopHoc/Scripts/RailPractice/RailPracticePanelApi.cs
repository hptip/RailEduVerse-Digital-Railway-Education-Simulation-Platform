/// <summary>Lối vào công khai cho Bảng điều khiển chung (UttActionPanel – nút B trên VR, H trên Web).</summary>
public partial class RailPracticeManager
{
    public void PanelGuide() => ShowGuide(true);
    public void PanelBook() => OpenBook(-1);
    public void PanelNpc() { if (_npc != null) OpenNpc(); }
    public bool PanelHasNpc => _npc != null;
}
