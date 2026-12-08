using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// EQ-02: chọn bộ trang bị => mũ / giáp / áo choàng hiện đúng chỗ đầu của frame đang hiện; bỏ chọn / nhấp nháy => ẩn.
public class GearPlayTests
{
    private PlayerController player;
    private CharacterSpriteLayers layers;
    private string savedGear;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        savedGear = GearSelection.CurrentId;
        GearSelection.Set("");
        LogAssert.ignoreFailingMessages = true;
        yield return SceneManager.LoadSceneAsync("SampleScene", LoadSceneMode.Single);
        yield return null;
        LogAssert.ignoreFailingMessages = false;
        foreach (var e in Object.FindObjectsOfType<EnemyController>()) e.gameObject.SetActive(false);
        player = Object.FindObjectOfType<PlayerController>();
        layers = player.GetComponentInChildren<CharacterSpriteLayers>();
        yield return new WaitForSeconds(0.3f);
    }

    [TearDown]
    public void TearDown() => GearSelection.Set(savedGear);

    private SpriteRenderer Gear(string name)
    {
        Transform t = layers.transform.Find(name);
        return t != null ? t.GetComponent<SpriteRenderer>() : null;
    }

    [UnityTest]
    public IEnumerator Equip_ShowsGearOnHead_AndUnequipHides()
    {
        Assert.IsNull(Gear("GearHelm"), "chưa mặc => chưa tạo lớp trang bị (y như trước)");
        GearSelection.Set("iron");
        yield return null; yield return null;
        SpriteRenderer helm = Gear("GearHelm"), vest = Gear("GearVest"), cape = Gear("GearCape");
        Assert.IsNotNull(helm);
        GearSet iron = GearLibrary.Load().Find("iron");
        Assert.IsTrue(helm.enabled, "mũ hiện");
        Assert.IsTrue(helm.sprite == iron.helm || helm.sprite == iron.helmBack);
        Assert.IsTrue(cape.enabled, "áo choàng hiện");
        Assert.Less(cape.sortingOrder, layers.Body.sortingOrder, "áo choàng sau thân");
        Assert.Greater(helm.sortingOrder, vest.sortingOrder, "mũ trên giáp");
        Assert.Greater(layers.Overlay(0).sortingOrder, helm.sortingOrder, "vũ khí vẫn đè lên trên");
        Assert.IsTrue(GearLibrary.Load().TryGetAnchor(layers.Body.sprite, out GearAnchor a));
        Assert.Less(Vector2.Distance(helm.transform.localPosition, a.head), 0.001f, "mũ đặt tại tâm đầu frame đang hiện");

        layers.Visible = false; // nhấp nháy bất tử
        yield return null;
        Assert.IsFalse(helm.enabled || vest.enabled || cape.enabled, "ẩn theo nhân vật");
        layers.Visible = true;

        GearSelection.Set("");
        yield return null;
        Assert.IsFalse(helm.enabled || vest.enabled || cape.enabled, "bỏ chọn => ẩn");
    }

    [UnityTest]
    public IEnumerator Gear_FollowsHeadWhileRunning()
    {
        GearSelection.Set("ember");
        player.Rigidbody.velocity = new Vector2(4f, 0f);
        SpriteRenderer helm = null;
        int checkedFrames = 0;
        for (int i = 0; i < 30; i++)
        {
            yield return null;
            helm = helm != null ? helm : Gear("GearHelm");
            if (helm == null || !GearLibrary.Load().TryGetAnchor(layers.Body.sprite, out GearAnchor a)) continue;
            Assert.Less(Vector2.Distance(helm.transform.localPosition, a.head), 0.001f, "frame " + layers.Body.sprite.name);
            checkedFrames++;
        }
        Assert.Greater(checkedFrames, 20, "đa số frame có neo");
    }
}
