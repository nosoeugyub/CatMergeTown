using UnityEngine;

public interface IFireData
{
   void GetAimingData(out Vector3 origin, out Vector3 direction);

    void GetCurveData(out Vector3 firePoint, out Vector3 targetPoint, out Vector3 middlePoint);


}