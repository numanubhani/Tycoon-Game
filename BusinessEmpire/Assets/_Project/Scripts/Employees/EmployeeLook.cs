using BusinessEmpire.Core;
using UnityEngine;

namespace BusinessEmpire.Employees
{
    /// <summary>
    /// Shared employee body (on the employee prefab): uniform colour, name tag,
    /// speech bubble and the point where carried boxes are held.
    /// </summary>
    public class EmployeeLook : MonoBehaviour
    {
        [SerializeField] Renderer body;
        [SerializeField] Transform holdPoint;

        public Transform HoldPoint => holdPoint != null ? holdPoint : transform;

        public void Apply(string label, Color uniform)
        {
            if (body != null)
            {
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", uniform);
                body.SetPropertyBlock(block);
            }
            var tag = GetComponent<NameTag>();
            if (tag == null) tag = gameObject.AddComponent<NameTag>();
            tag.Set(label, Color.Lerp(uniform, Color.white, 0.5f));
        }
    }
}
