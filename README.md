<picture>
  <source media="(prefers-reduced-motion: reduce)" srcset="docs/img/ponte-360.png">
  <img alt="Ponte 360 para Windows. O controle se inclina quando você aperta os botões de ombro e os gatilhos." src="docs/img/ponte-360.gif" width="100%">
</picture>

<p align="center">
  Use seu controle USB ou Bluetooth em jogos de PC que só aceitam <strong>XInput</strong>.<br>
  O Ponte 360 cria um <strong>Xbox 360 virtual</strong> e mostra os botões que você aperta.
</p>

<p align="center">
  <a href="https://github.com/albeertsan/ponte-360/releases/latest"><img src="docs/img/baixar.svg" alt="Baixar o Ponte 360 para Windows" width="246" height="46"></a>
</p>

<p align="center">
  <strong>v1.5</strong> &nbsp; · &nbsp; Windows 10/11 x64 &nbsp; · &nbsp; <a href="#licença">Uso&nbsp;não&nbsp;comercial</a>
</p>

![Demonstração do Ponte 360 com comandos e bateria simulados e Xbox 360 virtual ativo como jogador 1](docs/img/controle.png)

## Como jogar

1. Conecte o controle por USB ou Bluetooth. Abra **Ponte 360.exe** e aperte um botão para conferir a resposta na tela.
2. Clique em **Ativar Xbox**. Na primeira vez, se aparecer **Instalar driver e ativar Xbox**, confirme a instalação no Windows.
3. Quando aparecer o número do jogador, abra o jogo. Pode fechar a janela pelo **X**. O Ponte 360 continua funcionando na bandeja, perto do relógio.

O app requer .NET Framework 4.8. A emulação usa o [ViGEmBus 1.22.0](https://github.com/nefarius/ViGEmBus/releases/tag/v1.22.0), cujo [projeto foi arquivado em 2023](https://github.com/nefarius/ViGEmBus). O instalador do driver vem incluído, tem assinatura digital e pede permissão de administrador. O executável do Ponte 360 não tem assinatura digital.

## Controles compatíveis

| Controle | Como usar |
| --- | --- |
| Joystick ou gamepad HID | Comece com o mapeamento automático. Se necessário, escolha ABXY ou Android. |
| DualShock 4, DualSense e similares | Se os botões estiverem trocados, abra **Mais opções → Mapeamento → PlayStation → Aplicar**. |
| Controle que já usa XInput | Abra o jogo diretamente. O Ponte 360 mostra os comandos sem criar outro controle. |

O Windows precisa reconhecer o dispositivo como controle de jogo. O Ponte 360 usa um controle por vez. A leitura de DualShock 4 e DualSense foi testada com dados simulados e ainda precisa de confirmação em aparelhos físicos.

## Ajuste do seu jeito

<details>
<summary><strong>Calibrar os analógicos e os gatilhos</strong></summary>

Clique em **Calibrar controle**, solte os analógicos e siga os movimentos destacados. O assistente pula as etapas ausentes no seu controle. Confira o resultado antes de salvar.

![Calibração guiada com o analógico em destaque](docs/img/calibrar.png)

</details>

<details>
<summary><strong>Trocar os botões e salvar perfis por jogo</strong></summary>

Em **Mais opções → Mapeamento**, clique na lupa ao lado do comando e pressione o botão físico desejado. No esquema PlayStation, **✕ vira A**, **○ vira B**, **□ vira X** e **△ vira Y**.

![Mapeamento de botões, direcionais, eixos e gatilhos](docs/img/botoes.png)

Para criar um perfil, use o botão **•••** em **Mais opções**. Os perfis ficam separados por modelo de controle.

</details>

<details>
<summary><strong>Corrigir um analógico que se move sozinho</strong></summary>

Em **Mais opções → Ajustes finos**, aumente a zona morta aos poucos até o ponto ficar parado no centro. Você também pode ajustar a sensibilidade e inverter os eixos.

![Ajustes de zona morta, sensibilidade e sentido dos eixos](docs/img/ajustes.png)

</details>

## Dúvidas frequentes

**O jogo recebe o mesmo comando duas vezes.** O controle físico continua visível. Escolha apenas o Xbox virtual no jogo. Na Steam, se necessário, desative a Entrada Steam nas propriedades desse jogo.

**Por que aparece “Bateria —”?** O indicador depende dos dados enviados pelo controle ou pelo Windows. O traço indica que a leitura está indisponível. Alguns modelos informam apenas uma estimativa.

**Tem vibração?** A versão 1.5 ainda não transmite vibração ao controle físico.

**Como encerro o programa?** Clique com o botão direito no ícone perto do relógio e escolha **Sair do Ponte 360**.

## Código-fonte

O projeto usa C# e WPF. Para compilar a versão 1.5 ou executar os testes, siga as [instruções de compilação](src/LEIA-ME.md).

## Licença

O código do Ponte 360 é público e segue a [PolyForm Noncommercial 1.0.0](LICENSE.md). Você pode jogar, estudar o código, fazer alterações e compartilhar cópias para fins não comerciais, respeitando os [termos da licença](https://polyformproject.org/licenses/noncommercial/1.0.0). Ao compartilhar, inclua a licença ou o link para ela e preserve os avisos exigidos.

**O uso comercial exige autorização separada**, salvo quando já permitido pelos termos da licença. Os componentes de terceiros mantêm suas próprias licenças, incluindo [MIT para o ViGEm.Client](src/ViGEm.NET.LICENSE.txt) e [BSD 3-Clause para o ViGEmBus](src/ViGEmBus.LICENSE.txt).

