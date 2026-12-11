퍼즐 시스템

구조물을 설치
구조물에 파판12의 갬빗시스템 설정(조건, 행동부여)
구조물 배치후 플레이 -> 스테이지 클리어 조건 달성시 클리어.

1.ElementType 맨 끝(Wall 뒤)에 Structure 추가
DefineEmpty()처럼 DefineStructure()를 만들어 코드에서 자동 정의 (State = Wall)
Initialize의 누락 검사에서 Structure도 정의된 것으로 표시

