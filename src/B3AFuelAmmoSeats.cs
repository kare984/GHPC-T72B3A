using UnityEngine;

namespace B3AMod
{
    internal static class B3AFuelAmmoSeats
    {
        internal static void Apply(Transform root)
        {
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                switch (mf.name)
                {
                    case "ammo_body_23_xray":
                        mf.transform.localPosition = new Vector3(-0.020297165f, 0.035000000f, -0.064091969f);
                        break;
                    case "ammo_body_30_xray":
                        mf.transform.localPosition = new Vector3(0.007221584f, 0.035000000f, -0.030758083f);
                        break;
                    case "ammo_body_37_xray":
                        mf.transform.localPosition = new Vector3(-0.034428711f, 0.035000000f, 0.097625089f);
                        break;
                    case "ammo_body_38_xray":
                        mf.transform.localPosition = new Vector3(-0.038830824f, 0.035000000f, 0.119053054f);
                        break;
                    case "ammo_body_39_xray":
                        mf.transform.localPosition = new Vector3(-0.044318290f, 0.035000000f, 0.092001653f);
                        break;
                    case "ammo_body_40_xray":
                        mf.transform.localPosition = new Vector3(-0.027321215f, 0.035000000f, 0.105273110f);
                        break;
                    case "ammo_body_41_xray":
                        mf.transform.localPosition = new Vector3(-0.032682676f, 0.035000000f, 0.089933977f);
                        break;
                    case "ammo_body_42_xray":
                        mf.transform.localPosition = new Vector3(-0.031074543f, 0.035000000f, 0.076771571f);
                        break;
                    case "ammo_body_43_xray":
                        mf.transform.localPosition = new Vector3(-0.010470886f, 0.035000000f, 0.033195998f);
                        break;
                    case "ammo_body_44_xray":
                        mf.transform.localPosition = new Vector3(-0.023799295f, 0.035000000f, 0.017093223f);
                        break;
                    case "ammo_body_45_xray":
                        mf.transform.localPosition = new Vector3(-0.021389694f, 0.035000000f, -0.010872054f);
                        break;
                    case "ammo_body_35_xray":
                        mf.transform.localPosition = new Vector3(0.000000000f, -0.120270064f, 0.001274496f);
                        break;
                    case "ammo_body_36_xray":
                        mf.transform.localPosition = new Vector3(0.000000000f, -0.120232356f, -0.006655046f);
                        break;
                    case "ammo_body_33_xray":
                        mf.transform.localPosition = new Vector3(0.000000000f, -0.107729667f, -0.261350656f);
                        break;
                }
            }
        }
    }
}
