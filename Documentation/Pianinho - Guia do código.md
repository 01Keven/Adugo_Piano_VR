# Pianinho – Guia do código

Guia para entender onde cada coisa acontece e o que mexer quando algo der errado (por exemplo, no teste com o óculos). Vale para a branch `pianinho-v1`, Unity 6000.6.4f1.

Todo o código do Pianinho fica em `Assets/Pianinho/Scripts`, no namespace `Pianinho`. Os scripts são comentados em português: ao abrir um arquivo, comece pelo comentário logo acima da classe.

---

## 1. Mapa do projeto

### Pastas

| Pasta | O que tem |
|---|---|
| `Assets/Pianinho/Scenes/Pianinho.unity` | A cena do jogo (primeira do build) |
| `Assets/Pianinho/Scripts/Session` | As configurações da sessão (tudo o que o menu ajusta) |
| `Assets/Pianinho/Scripts/Keyboard` | Teclas, arco, calibração, medição de alcance |
| `Assets/Pianinho/Scripts/Game` | A partida: regras, sequência de teclas, resultado |
| `Assets/Pianinho/Scripts/Music` | Músicas e o player que toca os trechos |
| `Assets/Pianinho/Scripts/Records` | O relatório da sessão (CSV e resumo) |
| `Assets/Pianinho/Scripts/UI` | O menu dentro do VR |
| `Assets/Pianinho/Songs` | Fichas das músicas (`AsaBranca.asset`, `DoReMi.asset`), a lista `SongLibrary.asset` e os áudios em `Audio/` |
| `Assets/Pianinho/Settings/KeyPalette.asset` | As cores das teclas |
| `Assets/Pianinho/Materials` | Materiais das teclas e do chão |

### Objetos da cena

| Objeto | Componentes do Pianinho | Papel |
|---|---|---|
| **Pianinho** | `PianoKeyboard`, `KeyboardCalibration`, `ReachMeasurement`, `SegmentPlayer`, `RhythmGame`, `PatientRecordExporter` | É o centro do arco (fica logo abaixo da cabeça). Cria as teclas, roda a partida, toca a música e salva o relatório |
| **Main Menu** | `MainMenu` | Monta o menu em código e controla as páginas |
| **Gameplay Input Mode** | `GameplayInputMode` | Desliga teleporte e locomoção durante a partida |
| Complete XR Origin Set Up Hands Variant | (do template VR) | O jogador: cabeça, controles, mãos e os "dedos" de toque (`XRPokeInteractor`) |
| XRI Global Keyboard Manager | (exemplo do XR Interaction Toolkit) | Teclado virtual para digitar o nome |
| XR Interaction Manager, EventSystem, Global Volume, Directional Light, Floor | (Unity / template) | Infraestrutura da cena |

As teclas e o menu **não existem na cena fora do Play Mode**: são criados por código quando o jogo começa (`PianoKeyboard.Build` e `MainMenu.Build`). Por isso não adianta procurá-los na Hierarchy com o jogo parado.

### Os scripts em uma frase

**Sessão**
- `SessionConfig.cs` – Todas as opções da sessão, com valores padrão e limites (`Validate`). `Session.Current` é a sessão em uso; quem muda algo chama `Session.NotifyChanged()`, e quem precisa reagir escuta `Session.Changed`.

**Teclado**
- `PianoKeyboard.cs` – Cria as teclas (`Build`) e as posiciona no arco (`Layout`), toca o clique e repassa os toques (`KeyPressed`).
- `PianoKey.cs` – Uma tecla: detecta o toque direto, afunda a parte visual, muda de cor, vibra o controle.
- `PokeOnlyFilter.cs` – Faz a tecla aceitar só o toque direto (laser e grip são ignorados).
- `KeyPalette.cs` – As cores (atual, próxima, acerto, erro…).
- `KeyboardCalibration.cs` – Posiciona o arco (altura, direção) e os botões de ajuste (+/-).
- `ReachMeasurement.cs` – Mede o alcance em 5 s (frente, esquerda, direita) e o reset.

**Partida**
- `RhythmGame.cs` – As regras: qual tecla acende, se o toque foi certo ou errado, quando tocar o próximo trecho, pontuação, fim da música.
- `KeySequencer.cs` – Sorteia a sequência de teclas e decide quais teclas e qual mão valem para cada lado.
- `SessionResults.cs` – O registro da partida (cada toque e os totais).
- `GameplayInputMode.cs` – Liga/desliga teleporte e locomoção.

**Música**
- `SongData.cs` – A ficha de uma música: áudio, BPM, onde começa a primeira batida, compasso.
- `SongLibrary.cs` – A lista de músicas do menu (e a música de teste).
- `SegmentPlayer.cs` – Toca os trechos com precisão, emendados, em 2 canais.
- `SegmentEnvelope.cs` – Suaviza o começo e o fim de cada trecho (evita estalos).
- `TestSongFactory.cs` – Gera a "Música de teste" em código.

**Relatório e menu**
- `PatientRecordExporter.cs` – Salva `sessoes.csv`, o CSV de toques e o resumo.
- `MainMenu.cs` – As páginas do menu e o que cada botão faz.
- `UIFactory.cs` – Funções para montar painéis, linhas, textos e botões.

---

## 2. Como as peças conversam

```
            menu (MainMenu)
                 │  muda opções
                 ▼
   Session.Current (SessionConfig) ──Session.Changed──► PianoKeyboard (reposiciona o arco)
                 │                                     ► MainMenu (atualiza textos)
                 │ StartGame lê uma cópia
                 ▼
 dedo ──► PianoKey ──► PianoKeyboard ──► RhythmGame ──► SegmentPlayer (toca o trecho)
                                              │
                                              ├─► SessionResults (registra o toque)
                                              └─► Finished ──► MainMenu ──► PatientRecordExporter (salva)
```

Regra geral: **as opções moram em `SessionConfig`**. Para mudar um valor padrão (por exemplo, número de teclas, inclinação, alcance padrão), mude o valor inicial do campo em `SessionConfig.cs`.

---

## 3. O caminho de um toque (passo a passo)

Entendendo este caminho, dá para achar quase qualquer problema de "a tecla não funciona" ou "o som não sai".

1. **O dedo chega perto da tecla.** O `XRPokeInteractor` da mão ou do controle (no rig) entra no colisor da tecla. Em `PianoKey.cs`, `OnHoverEntered` guarda esse "dedo", e o `Update` afunda a parte visual conforme ele empurra.
2. **O dedo passa da profundidade do toque** (`pressDepth`, padrão 15 mm). O XR Interaction Toolkit gera um "select" na tecla. Só o toque direto consegue isso por causa do `PokeOnlyFilter` e do `XRPokeFilter` (configurado em `PianoKey.Setup`, direção de toque perpendicular à face da tecla).
3. **`PianoKey.OnSelectEntered`** vibra o controle (se houver) e dispara o evento `Pressed`, informando a tecla e a mão.
4. **`PianoKeyboard.OnKeyPressed`** toca o clique na posição da tecla e repassa o evento `KeyPressed`.
5. **`RhythmGame.OnKeyPressed`** decide o resultado:
   - nenhuma tecla azul acesa → **adiantado** (no guiado, se tocou a roxa) ou **tecla errada**;
   - tecla diferente da azul → **tecla errada**;
   - tecla certa com a mão do lado errado → **mão errada**;
   - senão → **acerto**: calcula pontos e o tempo de reação, agenda o próximo trecho em `SegmentPlayer.Schedule` e pinta a tecla de verde.
6. **`RhythmGame.Update`** acende a próxima tecla (azul): no modo guiado, quando o trecho agendado começa; no modo reflexo, quando o trecho termina. Também encerra a partida quando o último trecho acaba (`StopGame`).
7. **Registro:** cada toque vira um `PressRecord` em `SessionResults` (`RhythmGame.Record`). O menu escuta `RhythmGame.Pressed` para atualizar o placar.
8. **Fim:** `RhythmGame.StopGame` dispara `Finished` → `MainMenu.OnGameFinished` chama `PatientRecordExporter.Export` e mostra a página de resultado.

### As cores das teclas (`RhythmGame.Recolor`)

| Cor | Estado (`KeyState`) | Quando |
|---|---|---|
| Azul | `Current` | Tecla a tocar agora |
| Roxo | `Next` | Guiado: a seguinte, ou a que vem enquanto o trecho anterior não começou |
| Verde | `Correct` | Acerto (pisca por `m_FlashTime`, 0,35 s) |
| Vermelho | `Wrong` | Qualquer erro (pisca por 0,35 s) |
| Branco | `Idle` | Parada |

---

## 4. A música em trechos

- Cada música tem uma ficha `SongData` com **BPM** e **início da primeira batida** (`firstBeatOffset`). O trecho `n` começa em `firstBeatOffset + n × batidas_por_trecho × (60 / BPM)` segundos (`SongData.SegmentStart`).
- `SegmentPlayer.Schedule` toca um trecho em um dos 2 canais, começando exatamente quando o anterior termina (relógio de áudio `AudioSettings.dspTime`). Por isso o jogo nunca deixa mais de um trecho na fila: com 2 canais, um tocando e um esperando.
- A velocidade (`tempo`) muda o `pitch` do áudio: hoje acelerar também deixa o som mais agudo.
- **Asa Branca:** 115 BPM, primeira batida em 2,327 s, compasso 2 (valores medidos no áudio).

### Como acrescentar uma música

1. Copie o MP3 ou WAV para `Assets/Pianinho/Songs/Audio/`.
2. No Inspector do áudio, em **Load Type**, escolha **Decompress On Load** e clique em **Apply** (necessário para cortar trechos com precisão).
3. Na pasta `Assets/Pianinho/Songs`, clique com o botão direito → **Create → Pianinho → Song**. Preencha título, áudio (`clip`), BPM, início da primeira batida e batidas por compasso.
4. Abra `SongLibrary.asset` e acrescente a ficha na lista **Songs**.
5. A ficha `DoReMi.asset` já existe, só falta o áudio e o BPM.

Se o BPM ou o início estiverem errados, os trechos cortam fora do tempo da música: ajuste `firstBeatOffset` em passos pequenos (0,05 s) e ouça.

---

## 5. Arco, alcance e altura

- O objeto **Pianinho** é o centro do arco, posicionado `keyboardBelowHead` metros abaixo da cabeça (`KeyboardCalibration.PlaceArcCenter`).
- Cada tecla fica num ângulo entre `-arcAngle/2` e `+arcAngle/2` e a uma distância `SessionConfig.RadiusAt(ângulo)` = alcance naquela direção × `reachUse`. Entre a frente e os lados o alcance é interpolado.
- A tecla é girada para o jogador e inclinada `keyTilt` graus com a borda de trás para cima (`PianoKeyboard.Layout`).
- Se o arco ficar apertado demais para o número de teclas, `SessionConfig.Validate` abre o arco (`MinArcFor`) e `Layout` estreita as teclas.
- `maxBelowHead` é o limite de segurança: `keyboardBelowHead` nunca passa dele.
- Medição: `ReachMeasurement.Measure` amostra a posição dos "dedos" por 5 s e guarda a maior distância horizontal da cabeça em cada direção (frente = até 30° para cada lado).

---

## 6. Valores que dá para ajustar sem programar

### Padrões da sessão – em `SessionConfig.cs` (valor inicial de cada campo)

| Campo | Padrão | Limites | O que é |
|---|---|---|---|
| `keyCount` | 8 | 5–12 | Número de teclas |
| `pressDepth` | 0,015 m | 0,005–0,04 | Quanto afundar para contar o toque |
| `arcAngle` | 120° | 60–180 | Abertura do arco |
| `keyTilt` | 35° | 0–70 | Inclinação das teclas |
| `reachForward/Left/Right` | 0,56 m (`DefaultReach`) | 0,25–1,0 | Alcance quando não medido |
| `reachUse` | 0,75 | 0,5–1,0 | Parte do alcance usada |
| `keyboardBelowHead` | 0,45 m | 0,1–limite | Altura das teclas abaixo da cabeça |
| `maxBelowHead` | 0,65 m | 0,2–0,9 | Limite de quão baixo as teclas podem ir |
| `beatsPerSegment` | 4 | 1, 2, 4 | Batidas por toque |
| `tempo` | 1,0 | 0,5–1,5 | Velocidade |

### No Inspector (selecione o objeto na cena com o jogo parado)

Atenção: o valor que está **na cena** vale mais que o valor escrito no código.

| Objeto → componente | Campo | Padrão | Para quê |
|---|---|---|---|
| Pianinho → PianoKeyboard | Key Width / Min Key Width / Min Key Gap / Key Length / Key Height | 0,085 / 0,035 / 0,025 / 0,20 / 0,025 m | Tamanho das teclas |
| Pianinho → PianoKeyboard | Click On Press / Click Volume | sim / 0,35 | Clique ao tocar |
| Pianinho → SegmentPlayer | Volume | 0,6 | Volume da música |
| Pianinho → RhythmGame | Flash Time | 0,35 s | Tempo do verde/vermelho |
| Pianinho → RhythmGame | Points Per Hit / On Time Window / Close Window / Points Close / Points Late | 100 / 0,15 s / 0,4 s / 70 / 40 | Pontuação |
| Pianinho → KeyboardCalibration | Nudge Step | 0,03 m | Quanto "Subir/Descer" move |
| Pianinho → ReachMeasurement | Duration / Forward Half Angle | 5 s / 30° | Medição de alcance |
| Pianinho → PatientRecordExporter | Desktop Root Override | vazio | Pasta do relatório no PC (vazio = Documentos) |
| Main Menu → MainMenu | Show Test Song | sim | Mostrar a "Música de teste" (desligue para a versão final) |
| Main Menu → MainMenu | Front Distance / Front Below Head | 0,65 / 0,12 m | Posição do menu |
| Main Menu → MainMenu | Playing Panel Angle / Playing Panel Scale | 50° / 0,6 | Posição e tamanho do painel do Parar |
| `Settings/KeyPalette.asset` | cores | – | Cores das teclas |
| `Songs/*.asset` | BPM, início, compasso | – | Encaixe dos trechos |

---

## 7. Se der errado no óculos, olhe aqui

| Sintoma | Onde olhar | O que tentar |
|---|---|---|
| A tecla não responde ao toque | `PianoKey.Setup` (colisor, `XRPokeFilter`); `pressDepth` | Diminuir o "Toque" no menu (ex.: 10 mm). Conferir se o rig tem o `Poke Interactor` ativo nas mãos/controles |
| A tecla dispara sem querer / fácil demais | `pressDepth` | Aumentar o "Toque" no menu (20–25 mm) |
| O laser aperta teclas (não deveria) | `PokeOnlyFilter.cs` e `PianoKey.Setup` (onde o filtro é adicionado) | Conferir se o filtro está sendo adicionado em `hoverFilters` e `selectFilters` |
| As teclas estão longe, perto ou na altura errada | Tela de ajuste; `SessionConfig` (padrões) | Medir alcance, "Alcance usado", "Pelas mãos", "Subir/Descer". Para mudar o padrão: `DefaultReach`, `reachUse`, `keyboardBelowHead` |
| O arco aparece de lado ou atrás | `KeyboardCalibration.PlaceInFront` (usa a direção da cabeça ao iniciar) | Tocar "Na frente" olhando para a frente |
| O menu aparece longe, perto ou fora de vista | `MainMenu.PlaceInFront` / `PlaceBesideKeyboard` | Ajustar Front Distance / Front Below Head / Playing Panel Angle no Inspector |
| A música não toca | Ficha da música (`clip` vazio?), `SegmentPlayer.Schedule` | Conferir se o áudio está com Load Type = Decompress On Load e o volume em `SegmentPlayer` |
| A música corta, estala ou atrasa | `SegmentPlayer.cs`, `SegmentEnvelope.cs` | Aumentar `Schedule Lead` (0,04 → 0,08 s). No console, o aviso "mais de um trecho na fila" indica problema na regra da fila em `RhythmGame` |
| Os trechos cortam fora do tempo da música | Ficha da música (`bpm`, `firstBeatOffset`) | Ajustar o início em passos de 0,05 s |
| A tecla azul não acende / o jogo trava numa tecla | `RhythmGame.Update` (`LightTarget`) | Conferir se o trecho começou a tocar (`m_QueuedStartDsp`); no reflexo, a tecla só acende quando o trecho acaba |
| Contou "mão errada" sem motivo | `KeySequencer.HandAllowed`; opção "Lado" | Conferir o lado escolhido no menu. Hand tracking pode trocar a mão detectada |
| Não dá para digitar o nome | XRI Global Keyboard Manager na cena; `MainMenu.CreateNameField` | Conferir se o teclado virtual aparece ao tocar no campo |
| O relatório não aparece no computador | `PatientRecordExporter.ResolveRoot` e `MakeVisibleOverUsb` | Procurar em `Documents/Pianinho` e também em `Android/data/<pacote>/files/Pianinho`. A tela final mostra a pasta usada. Às vezes é preciso desconectar e reconectar o cabo |
| Sai do lugar com o joystick durante a música | `GameplayInputMode.EnterGameplay` | Conferir se os `LocomotionProvider` estão sendo desligados |
| Tontura / desconforto | Global Volume (pós-processamento), inclinação, altura | Reduzir efeitos e ajustar inclinação/altura |

### Como ver erros

- **No Editor:** janela **Console** (Window → General → Console). Mensagens do Pianinho começam com `Pianinho:`.
- **No Quest:** os mesmos logs aparecem no `adb logcat` (filtre por `Unity`) ou no Meta Quest Developer Hub, com o óculos ligado ao PC por cabo.
- Para investigar, dá para acrescentar `Debug.Log("...")` no ponto suspeito (por exemplo, no começo de `RhythmGame.OnKeyPressed`).

---

## 8. Cuidados

- **Ainda não foi feito nem testado um build para o Quest.** Antes do laboratório: trocar a plataforma para Android (File → Build Profiles), conferir em Project Settings → XR Plug-in Management → OpenXR (aba Android) se o grupo de recursos do Meta Quest e o hand tracking estão ligados, e gerar o APK.
- O **XR Interaction Simulator** aparece sozinho no Play Mode do Editor e não vai para o build. Se usar o Quest ligado ao PC (Link) no Editor, desligue-o em Project Settings → XR Plug-in Management → XR Interaction Toolkit.
- A janela de boas-vindas do template VR ("VR Project Template") pode travar o Editor no Play Mode: feche e desmarque "Display on Startup".
- Não edite os arquivos `.unity`, `.prefab` e `.asset` como texto: use o Editor.
- Não commitar `.vsconfig`, `*.slnx` nem a pasta `Assets/_Recovery`.
- No Editor, o relatório é salvo em **Documentos/Pianinho** do seu computador (ou na pasta do campo Desktop Root Override).
