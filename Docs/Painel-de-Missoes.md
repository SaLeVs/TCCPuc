# Painel de missões do HUD: onde fica cada coisa

Todo item do painel **MISSÕES** tem o mesmo formato: **ícone + título + linha + texto**.
O visual de todos vem de um único prefab: `Assets/Prefabs/Ui/MissionInstructions.prefab`.

| Antes | Depois |
|---|---|
| ![antes](painel-missoes-antes.png) | ![depois](painel-missoes-depois.png) |

## Os dois tipos de item

| Tipo | Prefab usado | De onde vem o texto | De onde vem título e ícone |
|---|---|---|---|
| Missão (principal ou secundária) | `Assets/Prefabs/Ui/MissionInstructions.prefab` | `instructions` do asset da missão | `missionName` e `missionImage` do asset da missão |
| Aviso final de fuga | `Assets/Prefabs/Ui/MissionMessage.prefab` (variante do de cima) | campos `messageFor...` dos managers de fuga | campos `Title` e `Icon` do componente `MissionMessageUi` no `MissionMessage.prefab` |

Quem coloca os itens no painel: `PlayerMissionHolderUi` no `Assets/Prefabs/Ui/MissionHolder.prefab`
(campo `Mission Instructions Prefab` para as missões, `Message Prefab` para o aviso).

## Missões: texto e ícone

Cada missão é um asset `MissionSO`:

| Missão | Asset | Ícone |
|---|---|---|
| Laerte (principal) | `Assets/Scriptable_objects/Contracts/Main_missions/Mission Laerte.asset` | `Assets/Sprites/MissionsIcons/UI_MonsterMission.png` |
| Caixas fora do lugar | `Assets/Scriptable_objects/Contracts/Secundary_missions/Mission Box.asset` | `UI_BoxIconMission.png` |
| Faça-se a luz | `.../Secundary_missions/Mission Lamps.asset` | `UI_LightIconMission.png` |
| Exaustor | `.../Secundary_missions/Mission Pipes.asset` | `UI_PipeIconMission.png` |
| Ajuste o som | `.../Secundary_missions/Mission Sound.asset` | `UI_SoundIconMission.png` |

No Inspector do asset:
- **Mission Name**: título (a linha em negrito ao lado do ícone).
- **Instructions**: texto embaixo da linha.
- **Mission Image**: ícone (sprite; os ícones ficam em `Assets/Sprites/MissionsIcons/`).

## Aviso final de fuga

Só aparece um aviso por vez (o novo substitui o anterior), sempre no fim da lista.

**Título e ícone** (iguais para os três avisos): abrir `Assets/Prefabs/Ui/MissionMessage.prefab`,
componente `MissionMessageUi`:
- **Title**: hoje `Fuga`.
- **Icon**: hoje `Assets/Sprites/MissionsIcons/UI_RunAwayMission.png` (a fita).

**Texto** de cada momento:

| Quando aparece | Prefab | Campo |
|---|---|---|
| Missão principal feita, audiência ainda não | `Assets/Prefabs/Managers/MainDoorEscape.prefab` | `Message For Audience Pending` |
| Missão principal + audiência feitas (levar a fita ao totem) | `Assets/Prefabs/Managers/MainDoorEscape.prefab` | `Message For All Objectives Completion` |
| Todas as fitas no totem, portas abertas | `Assets/Prefabs/Managers/EscapeDoorManager.prefab` | `Message For Doors Open` |

Os dois managers ficam dentro de `Assets/Prefabs/Rooms/Fixed/EscapeRoom.prefab` (a cena Game não
sobrescreve esses textos; se um dia sobrescrever, o campo aparece em negrito no Inspector da cena).

## Mudar o visual de todos de uma vez

Editar `Assets/Prefabs/Ui/MissionInstructions.prefab` (fonte, cores, tamanhos, a linha `Line`,
o tamanho do `Icon`). O `MissionMessage.prefab` é uma **variante** dele, então herda tudo.
Não mexa no visual direto no `MissionMessage.prefab`, senão ele deixa de ficar igual.

## Adicionar uma missão nova

1. Duplicar um asset de `Assets/Scriptable_objects/Contracts/Secundary_missions/` (Ctrl+D).
2. Trocar **Mission ID** (número que nenhuma outra missão usa), **Mission Name**, **Instructions**
   e **Mission Image**.
3. Ligar o asset ao contrato/puzzle como as outras missões (o painel aparece sozinho quando a missão
   chega ao jogador e some quando ela termina).

Ícone novo: importar o PNG em `Assets/Sprites/MissionsIcons/` com **Texture Type = Sprite (2D and UI)**.

## Scripts envolvidos

- `Assets/Scripts/Missions/MissioninstructionsUI.cs`: preenche título/texto/ícone de uma missão.
- `Assets/Scripts/Missions/MissionMessageUi.cs`: preenche o aviso (texto vindo da rede, título e
  ícone do prefab).
- `Assets/Scripts/Missions/PlayerMissionHolderUi.cs`: cria e remove os itens no painel.
- `Assets/Scripts/Audience/MainDoorEscapeManager.cs` e `Assets/Scripts/Objects/EscapeRoomManager.cs`:
  mandam os avisos para todos os jogadores.
