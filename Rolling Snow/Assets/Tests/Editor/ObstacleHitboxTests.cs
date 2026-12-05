using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

// 게임 씬의 나무·바위가 모두 같은 규칙(작은 타원 판정 + 판정 그림자)을 따르는지 확인한다.
public class ObstacleHitboxTests
{
    [Test]
    public void AllTreesAndRocks_UseSmallTriggerEllipse_WithShadow()
    {
        string prev = EditorSceneManager.GetActiveScene().path;
        EditorSceneManager.OpenScene(ObstacleHitboxTool.ScenePath);
        try
        {
            var obstacles = Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(sr => sr.sprite != null && ObstacleHitboxTool.Shapes.ContainsKey(sr.sprite.name)).ToArray();
            Assert.Greater(obstacles.Length, 0, "장애물이 없음");

            foreach (var sr in obstacles)
            {
                var go = sr.gameObject;
                Assert.AreEqual("Obstacle", go.tag, $"{go.name}: 장애물 태그가 아님(생김새가 같은데 통과되면 헷갈림)");
                var cols = go.GetComponents<Collider2D>();
                Assert.AreEqual(1, cols.Length, $"{go.name}: 판정이 하나가 아님");
                var cap = cols[0] as CapsuleCollider2D;
                Assert.IsNotNull(cap, $"{go.name}: 타원(Capsule) 판정이 아님");
                Assert.IsTrue(cap.isTrigger, $"{go.name}: 트리거가 아님");

                // 판정 넓이는 그림 경계의 20% 미만(외곽선 전체 판정이면 50%가 넘음)
                var b = sr.sprite.bounds;
                float ratio = cap.size.x * cap.size.y / (b.size.x * b.size.y);
                Assert.Less(ratio, 0.20f, $"{go.name}: 판정이 그림에 비해 너무 큼({ratio:P0})");

                var shadow = go.transform.Find(ObstacleHitboxTool.ShadowName);
                Assert.IsNotNull(shadow, $"{go.name}: 판정 그림자 없음");
                Assert.AreEqual((Vector2)shadow.localPosition, cap.offset, $"{go.name}: 그림자와 판정 위치가 다름");
            }
        }
        finally
        {
            if (!string.IsNullOrEmpty(prev)) EditorSceneManager.OpenScene(prev);
        }
    }
}
