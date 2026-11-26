using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kore.Utils.Core;
using UnityEngine.Serialization;
using System;


public class Bootstrap : MonoBehaviour
{
    [Space(20)]
    [Header("Prefab")]
    [Tooltip("Đăng ký vào Service: Service.Get<PrefabRegistrySO>()")]
    [SerializeField] private PrefabRegistrySO prefabRegistry;

    [Tooltip("FPS mục tiêu (Android mặc định chỉ 30). Tắt vSync để giá trị này có hiệu lực cả trên PC / Editor")]
    [SerializeField] private int targetFrameRate = 60;

    [Tooltip("Cạnh ngắn tối đa của độ phân giải render (pixel). Màn lớn hơn => hạ xuống giữ tỉ lệ; 0 = luôn render độ phân giải gốc")]
    [SerializeField] private int maxRenderShortSide = 1080;

/*    [Space(20)]
    [Header("Popup")]
    public PopupWinGame popupWinGame;
    public PopupRevive popupRevive;
    public PopupSetting popupSetting;
    public PopupTutorial popupTutorial;
    public ToastMessage toastMessage; */
    
    [Space(20)]
    [Header("Animation Curve")]
    public AnimationCurve bounceCurve;

    public AnimationCurve inBack;
    public AnimationCurve consumerScaleCurve;
    public AnimationCurve outBack;
    // public AnimationCurve 
    
    
    
    void Awake()
    {
        if (Service.IsSet<Bootstrap>())
        {
            Destroy(this.gameObject);
            return;
        }

        Service.Set<Bootstrap>(this);
        Service.Set<PrefabRegistrySO>(prefabRegistry);
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = targetFrameRate;
        LimitRenderResolution();
    }

    // Giới hạn độ phân giải render theo CẠNH NGẮN của màn (đỡ nóng máy / pin trên màn 1.5K–2K), giữ đúng tỉ lệ.
    // Trước đây ép chiều NGANG = 720 (viết cho game dọc) => màn ngang 2800×1260 chỉ render ~720×324, cả màn vỡ hình.
    private void LimitRenderResolution()
    {
        int w = Screen.width, h = Screen.height; // theo hướng màn hiện tại
        int shortSide = Mathf.Min(w, h);
        if (maxRenderShortSide <= 0 || shortSide <= maxRenderShortSide) return;
        float scale = (float)maxRenderShortSide / shortSide;
        Screen.SetResolution(Mathf.RoundToInt(w * scale), Mathf.RoundToInt(h * scale), true);
    }

    
}