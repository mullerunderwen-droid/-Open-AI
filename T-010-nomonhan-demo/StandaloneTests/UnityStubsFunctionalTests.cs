using System;
using UnityEngine;

namespace Nomonhan.Tests.Standalone
{
    public class UnityStubsFunctionalTests
    {
        private class CustomTestComponent : MonoBehaviour
        {
            public int CustomValue = 42;
        }

        [NomonhanTest("Verifies GameObject AddComponent, GetComponent, and hierarchy queries operate functionally in memory")]
        public void TestGameObjectAndComponentLifecycle()
        {
            var go = new GameObject("TestRoot");
            Assert.AreEqual("TestRoot", go.name);
            Assert.IsNotNull(go.transform);
            Assert.AreEqual(go, go.transform.gameObject);

            // Add standard component
            var boxCol = go.AddComponent<BoxCollider>();
            Assert.IsNotNull(boxCol);
            Assert.AreEqual(go, boxCol.gameObject);
            Assert.AreEqual(go.transform, boxCol.transform);

            // GetComponent
            var fetchedBox = go.GetComponent<BoxCollider>();
            Assert.AreEqual(boxCol, fetchedBox);

            var fetchedBase = go.GetComponent<Collider>();
            Assert.AreEqual(boxCol, fetchedBase);

            // Custom MonoBehaviour component
            var customComp = go.AddComponent<CustomTestComponent>();
            Assert.IsNotNull(customComp);
            Assert.AreEqual(42, customComp.CustomValue);
            Assert.AreEqual(customComp, go.GetComponent<CustomTestComponent>());

            // GetComponentsInChildren
            var childGo = new GameObject("ChildObj");
            childGo.transform.SetParent(go.transform);
            var childCol = childGo.AddComponent<SphereCollider>();

            var allCols = go.GetComponentsInChildren<Collider>();
            Assert.AreEqual(2, allCols.Length, "Should find 2 colliders in children");
        }

        [NomonhanTest("Verifies Transform hierarchy parent/child linking, Find, and world coordinate transformations")]
        public void TestTransformHierarchyAndMath()
        {
            var parentGo = new GameObject("ParentNode");
            var parent = parentGo.transform;
            parent.position = new Vector3(100f, 50f, 200f);

            var childGo = new GameObject("TurretPivot");
            var child = childGo.transform;
            child.SetParent(parent, worldPositionStays: false);
            child.localPosition = new Vector3(0f, 5f, 10f);

            var subChildGo = new GameObject("GunBarrelPivot");
            var subChild = subChildGo.transform;
            subChild.SetParent(child, worldPositionStays: false);
            subChild.localPosition = new Vector3(0f, 0f, 15f);

            // Check parent-child count
            Assert.AreEqual(1, parent.childCount);
            Assert.AreEqual(child, parent.GetChild(0));
            Assert.AreEqual(parent, child.parent);

            // Hierarchical path Find
            var foundDirect = parent.Find("TurretPivot");
            Assert.AreEqual(child, foundDirect);

            var foundNested = parent.Find("TurretPivot/GunBarrelPivot");
            Assert.AreEqual(subChild, foundNested);

            // TransformPoint / position propagation
            Assert.AreEqual(100f, child.position.x, 0.01f);
            Assert.AreEqual(55f, child.position.y, 0.01f);
            Assert.AreEqual(210f, child.position.z, 0.01f);

            Assert.AreEqual(100f, subChild.position.x, 0.01f);
            Assert.AreEqual(55f, subChild.position.y, 0.01f);
            Assert.AreEqual(225f, subChild.position.z, 0.01f);
        }

        [NomonhanTest("Verifies Vector3 and Quaternion 3D spatial rotations and angle calculations")]
        public void TestVector3AndQuaternionMath()
        {
            // Vector3 operations
            Vector3 a = new Vector3(3f, 0f, 0f);
            Vector3 b = new Vector3(0f, 4f, 0f);
            Assert.AreEqual(5f, Vector3.Distance(a, b), 0.001f);
            Assert.AreEqual(0f, Vector3.Dot(a, b), 0.001f);

            Vector3 cross = Vector3.Cross(Vector3.right, Vector3.up);
            Assert.AreEqual(Vector3.forward, cross);

            // Quaternion Euler rotation: 90 deg around Y
            Quaternion rotY90 = Quaternion.Euler(0f, 90f, 0f);
            Vector3 forwardRotated = rotY90 * Vector3.forward;

            // Rotating forward (0, 0, 1) by 90 deg around Y points right (1, 0, 0)
            Assert.AreEqual(1f, forwardRotated.x, 0.01f);
            Assert.AreEqual(0f, forwardRotated.y, 0.01f);
            Assert.AreEqual(0f, forwardRotated.z, 0.01f);

            // Quaternion Angle
            float angle = Quaternion.Angle(Quaternion.identity, rotY90);
            Assert.AreEqual(90f, angle, 0.5f);

            // LookRotation
            Quaternion lookNorth = Quaternion.LookRotation(new Vector3(0f, 0f, 10f));
            Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, lookNorth), 0.01f);
        }

        [NomonhanTest("Verifies Mathf standard utility calculations")]
        public void TestMathfOperations()
        {
            Assert.AreEqual(5f, Mathf.Clamp(10f, 0f, 5f), 0.001f);
            Assert.AreEqual(0f, Mathf.Clamp(-10f, 0f, 5f), 0.001f);
            Assert.AreEqual(3f, Mathf.Clamp(3f, 0f, 5f), 0.001f);

            Assert.AreEqual(0.5f, Mathf.Lerp(0f, 1f, 0.5f), 0.001f);
            Assert.AreEqual(50f, Mathf.Lerp(0f, 100f, 0.5f), 0.001f);

            Assert.IsTrue(Mathf.Approximately(1.0000001f, 1.0f));
            Assert.AreEqual(3.14159f, Mathf.PI, 0.001f);
            Assert.AreEqual(90f, 90f * Mathf.Deg2Rad * Mathf.Rad2Deg, 0.001f);
        }
    }
}
