
// 모든 드랍 아이템이 상속받을 인터페이스
public interface ISpawnableItem
{
    void OnSpawn(object data); // 생성 시 필요한 데이터를 넘겨받음
}