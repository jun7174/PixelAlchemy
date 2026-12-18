퍼즐 시스템

구조물을 설치
구조물에 파판12의 갬빗시스템 설정(조건, 행동부여)
구조물 배치후 플레이 -> 스테이지 클리어 조건 달성시 클리어.

구조물 추가 목록 : 배수구(삭제), 문(on , off ) , 점화기 (불)

SimulationClock.DoTick() 하위에 goalManager로 목표판정생성

StageGoal	: 추상클래스, 모든 목표의 공통 틀 (진행 중 / 성공 / 실패) , 현상태와 HUD문구필요
DeliveryGoal	: StageGoal상속받아서 첫 번째 목표 -> 납품구에 N개 모으기 , 납품구와 납품구 개수만 읽는다.
GoalManager	목표들을 모아 클리어인지 판단하고, 클리어 틱 기록

SimulationClock : 성공시 멈춤기능 추가수정
SandboxController : HUD에 목표 진행 클리어 체크표시 수정
