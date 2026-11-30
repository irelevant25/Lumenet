namespace DmxBox.Tests.Import;

/// <summary>
/// A workspace of QLC+ made for the tests: a bit of every part the import takes, as QLC+ 4.12 writes
/// them (with its namespace), and some it leaves out.
/// </summary>
internal static class QlcWorkspaceFile
{
    /// <summary>The kind the page finds in QLC+'s library for the fixtures "Maker Spot", "4 Channel".</summary>
    public static QlcKind Spot { get; } = new(
        "Maker",
        "Spot",
        "4 Channel",
        new FixtureType(0, "Maker", "Spot", "4 Channel", "qlcplus:Maker/Maker-Spot.qxf",
        [
            new FixtureChannel("Pan", "P"),
            new FixtureChannel("Tilt", "T"),
            new FixtureChannel("Dimmer", "D"),
            new FixtureChannel("Color", "X"),
        ]));

    /// <summary>
    /// Two spots of the library kind (addresses 1 and 5), a pack of three dimmers (11 to 13), a hazer of
    /// a kind not found (21, 22), and an RGB panel of four cells in universe 2; one more spot is in
    /// universe 17. Scenes, chasers, a sequence, collections, EFX, RGB matrices, a show and an audio
    /// function; a virtual console with frames, a solo frame, sliders, a pad, a clock, a label, a cue
    /// list, a speed dial and audio triggers; and outputs to Art-Net, sACN and a DMX USB interface.
    /// </summary>
    public const string Club = """
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE Workspace>
        <Workspace xmlns="http://www.qlcplus.org/Workspace" CurrentWindow="VirtualConsole">
         <Creator>
          <Name>Q Light Controller Plus</Name>
          <Version>4.12.7</Version>
          <Author>Someone</Author>
         </Creator>
         <Engine>
          <InputOutputMap>
           <BeatGenerator BeatType="Disabled" BPM="0"/>
           <Universe Name="Universe 1" ID="0">
            <Output Plugin="ArtNet" UID="192.0.2.10" Line="1">
             <PluginParameters outputIP="192.0.2.50" outputUni="3"/>
            </Output>
           </Universe>
           <Universe Name="Universe 2" ID="1">
            <Output Plugin="E1.31" UID="192.0.2.10" Line="1"/>
            <Output Plugin="DMX USB" UID="FT232R USB UART (S/N: A1)" Line="0"/>
           </Universe>
          </InputOutputMap>
          <Fixture>
           <Manufacturer>Maker</Manufacturer>
           <Model>Spot</Model>
           <Mode>4 Channel</Mode>
           <ID>0</ID>
           <Name>Spot left</Name>
           <Universe>0</Universe>
           <Address>0</Address>
           <Channels>4</Channels>
          </Fixture>
          <Fixture>
           <Manufacturer>Maker</Manufacturer>
           <Model>Spot</Model>
           <Mode>4 Channel</Mode>
           <ID>1</ID>
           <Name>Spot right</Name>
           <Universe>0</Universe>
           <Address>4</Address>
           <Channels>4</Channels>
          </Fixture>
          <Fixture>
           <Manufacturer>Generic</Manufacturer>
           <Model>Generic</Model>
           <Mode>3 Channel</Mode>
           <ID>2</ID>
           <Name>Pars</Name>
           <Universe>0</Universe>
           <Address>10</Address>
           <Channels>3</Channels>
          </Fixture>
          <Fixture>
           <Manufacturer>Generic</Manufacturer>
           <Model>RGBPanel</Model>
           <Mode>RGB</Mode>
           <Width>1000</Width>
           <Height>100</Height>
           <ID>3</ID>
           <Name>Panel</Name>
           <Universe>1</Universe>
           <Address>0</Address>
           <Channels>12</Channels>
          </Fixture>
          <Fixture>
           <Manufacturer>Other</Manufacturer>
           <Model>Hazer</Model>
           <Mode>2ch</Mode>
           <ID>4</ID>
           <Name>Hazer</Name>
           <Universe>0</Universe>
           <Address>20</Address>
           <Channels>2</Channels>
          </Fixture>
          <Fixture>
           <Manufacturer>Maker</Manufacturer>
           <Model>Spot</Model>
           <Mode>4 Channel</Mode>
           <ID>5</ID>
           <Name>Far away</Name>
           <Universe>16</Universe>
           <Address>0</Address>
           <Channels>4</Channels>
          </Fixture>
          <FixtureGroup ID="0">
           <Name>Spots</Name>
           <Size X="2" Y="1"/>
           <Head X="0" Y="0" Fixture="0">0</Head>
           <Head X="1" Y="0" Fixture="1">0</Head>
          </FixtureGroup>
          <FixtureGroup ID="1">
           <Name>Panel cells</Name>
           <Size X="4" Y="1"/>
           <Head X="0" Y="0" Fixture="3">0</Head>
           <Head X="1" Y="0" Fixture="3">1</Head>
           <Head X="2" Y="0" Fixture="3">2</Head>
           <Head X="3" Y="0" Fixture="3">3</Head>
          </FixtureGroup>
          <ChannelsGroup ID="0" Name="Pans" Value="0">0,0,1,0</ChannelsGroup>
          <Function ID="0" Type="Scene" Name="Warm wash">
           <Speed FadeIn="0" FadeOut="0" Duration="0"/>
           <FixtureVal ID="0">2,255,0,128</FixtureVal>
           <FixtureVal ID="2">0,200,2,100</FixtureVal>
          </Function>
          <Function ID="1" Type="Scene" Name="Blue panel">
           <Speed FadeIn="1000" FadeOut="2000" Duration="3000"/>
           <FixtureVal ID="3">2,255,5,255</FixtureVal>
           <FixtureVal ID="5">2,255</FixtureVal>
          </Function>
          <Function ID="2" Type="Chaser" Name="Chase">
           <Speed FadeIn="500" FadeOut="0" Duration="2000"/>
           <Direction>Forward</Direction>
           <RunOrder>PingPong</RunOrder>
           <SpeedModes FadeIn="Common" FadeOut="PerStep" Duration="Common"/>
           <Step Number="0" FadeIn="0" Hold="1000" FadeOut="300">0</Step>
           <Step Number="1" FadeIn="0" Hold="1000" FadeOut="400">1</Step>
           <Step Number="2" FadeIn="0" Hold="1000" FadeOut="0">7</Step>
          </Function>
          <Function ID="3" Type="Sequence" Name="Fades" BoundScene="4">
           <Speed FadeIn="0" FadeOut="0" Duration="0"/>
           <Direction>Backward</Direction>
           <RunOrder>SingleShot</RunOrder>
           <SpeedModes FadeIn="PerStep" FadeOut="PerStep" Duration="PerStep"/>
           <Step Number="0" FadeIn="100" Hold="4294967294" FadeOut="0" Values="4">0:2,255,0,128:2:0,200,2,100</Step>
           <Step Number="1" FadeIn="0" Hold="500" FadeOut="0" Values="1">2:1,77</Step>
          </Function>
          <Function ID="4" Type="Scene" Name="Fades bound">
           <Speed FadeIn="0" FadeOut="0" Duration="0"/>
           <FixtureVal ID="2">1,10</FixtureVal>
          </Function>
          <Function ID="5" Type="Collection" Name="Both looks">
           <Step Number="0">0</Step>
           <Step Number="1">1</Step>
          </Function>
          <Function ID="6" Type="Collection" Name="Look with motion">
           <Step Number="0">0</Step>
           <Step Number="1">7</Step>
           <Step Number="2">2</Step>
          </Function>
          <Function ID="7" Type="EFX" Name="Circle">
           <Speed FadeIn="0" FadeOut="1500" Duration="4000"/>
           <Direction>Forward</Direction>
           <RunOrder>Loop</RunOrder>
           <Algorithm>Circle</Algorithm>
           <Width>127</Width>
           <Height>64</Height>
           <Rotation>0</Rotation>
           <StartOffset>0</StartOffset>
           <IsRelative>0</IsRelative>
           <Axis Name="X">
            <Offset>127</Offset>
            <Frequency>2</Frequency>
            <Phase>90</Phase>
           </Axis>
           <Axis Name="Y">
            <Offset>64</Offset>
            <Frequency>3</Frequency>
            <Phase>0</Phase>
           </Axis>
           <Fixture>
            <ID>0</ID>
            <Head>0</Head>
            <Mode>Position</Mode>
            <Direction>Forward</Direction>
            <StartOffset>0</StartOffset>
           </Fixture>
           <Fixture>
            <ID>1</ID>
            <Head>0</Head>
            <Mode>Position</Mode>
            <Direction>Forward</Direction>
            <StartOffset>0</StartOffset>
           </Fixture>
           <PropagationMode>Serial</PropagationMode>
          </Function>
          <Function ID="8" Type="EFX" Name="Pan sweep">
           <Speed FadeIn="0" FadeOut="0" Duration="20000"/>
           <Direction>Backward</Direction>
           <RunOrder>Loop</RunOrder>
           <Algorithm>Line</Algorithm>
           <Width>100</Width>
           <Height>0</Height>
           <Rotation>0</Rotation>
           <IsRelative>1</IsRelative>
           <Fixture>
            <ID>1</ID>
            <Head>0</Head>
           </Fixture>
           <PropagationMode>Parallel</PropagationMode>
          </Function>
          <Function ID="9" Type="RGBMatrix" Name="Panel red">
           <Speed FadeIn="0" FadeOut="0" Duration="4294967294"/>
           <Direction>Forward</Direction>
           <RunOrder>Loop</RunOrder>
           <Algorithm Type="Plain"/>
           <MonoColor>4294901760</MonoColor>
           <ControlMode>RGB</ControlMode>
           <FixtureGroup>1</FixtureGroup>
          </Function>
          <Function ID="10" Type="RGBMatrix" Name="Plasma">
           <Speed FadeIn="0" FadeOut="0" Duration="500"/>
           <Direction>Forward</Direction>
           <RunOrder>Loop</RunOrder>
           <Algorithm Type="Script">Plasma (Colors)</Algorithm>
           <Color Index="0">4278255360</Color>
           <Color Index="1">4278190335</Color>
           <ControlMode>RGB</ControlMode>
           <FixtureGroup>1</FixtureGroup>
          </Function>
          <Function ID="11" Type="RGBMatrix" Name="Words">
           <Speed FadeIn="0" FadeOut="0" Duration="500"/>
           <Algorithm Type="Text">
            <Content>HELLO</Content>
           </Algorithm>
           <FixtureGroup>1</FixtureGroup>
          </Function>
          <Function ID="12" Type="Show" Name="Timeline">
           <TimeDivision Type="Time" BPM="120"/>
          </Function>
          <Function ID="13" Type="Audio" Name="Song">
           <Speed FadeIn="0" FadeOut="0" Duration="0"/>
           <Source>song.mp3</Source>
          </Function>
          <Function ID="14" Type="Chaser" Name="Cues">
           <Speed FadeIn="0" FadeOut="0" Duration="0"/>
           <Direction>Forward</Direction>
           <RunOrder>Loop</RunOrder>
           <SpeedModes FadeIn="PerStep" FadeOut="PerStep" Duration="PerStep"/>
           <Step Number="0" FadeIn="0" Hold="4294967294" FadeOut="0">0</Step>
           <Step Number="1" FadeIn="1000" Hold="2000" FadeOut="500">1</Step>
          </Function>
          <Monitor DisplayMode="1" ShowLabels="0">
           <Grid Width="10" Height="3" Depth="6" Units="0"/>
           <FxItem ID="0" XPos="2000" YPos="1000"/>
           <FxItem ID="1" XPos="8000" YPos="1000"/>
           <FxItem ID="2" XPos="5000" YPos="5000"/>
           <FxItem ID="4" XPos="1000" YPos="5000" GelColor="#00ff00"/>
          </Monitor>
         </Engine>
         <VirtualConsole>
          <Frame Caption="">
           <Appearance>
            <FrameStyle>None</FrameStyle>
            <ForegroundColor>Default</ForegroundColor>
            <BackgroundColor>Default</BackgroundColor>
            <BackgroundImage>None</BackgroundImage>
            <Font>Default</Font>
           </Appearance>
           <Button Caption="Blackout" ID="1" Icon="">
            <WindowState Visible="True" X="10" Y="10" Width="50" Height="50"/>
            <Action>Blackout</Action>
           </Button>
           <Frame Caption="Looks" ID="2">
            <WindowState Visible="True" X="0" Y="100" Width="400" Height="300"/>
            <Button Caption="Warm" ID="3" Icon="">
             <WindowState Visible="True" X="10" Y="10" Width="50" Height="50"/>
             <Function ID="0"/>
             <Action>Toggle</Action>
             <Key>Q</Key>
            </Button>
            <Button Caption="Blue" ID="4" Icon="">
             <WindowState Visible="True" X="60" Y="10" Width="50" Height="50"/>
             <Appearance>
              <BackgroundColor>4278190335</BackgroundColor>
             </Appearance>
             <Function ID="1"/>
             <Action>Flash</Action>
            </Button>
            <Button Caption="Nothing" ID="5" Icon="">
             <WindowState Visible="True" X="110" Y="10" Width="50" Height="50"/>
             <Action>Toggle</Action>
            </Button>
            <SoloFrame Caption="Pick one" ID="6">
             <WindowState Visible="True" X="0" Y="100" Width="200" Height="70"/>
             <Button Caption="Chase" ID="7" Icon="">
              <WindowState Visible="True" X="10" Y="10" Width="50" Height="50"/>
              <Function ID="2"/>
              <Action>Toggle</Action>
             </Button>
             <Button Caption="Both" ID="8" Icon="">
              <WindowState Visible="True" X="60" Y="10" Width="50" Height="50"/>
              <Function ID="5"/>
              <Action>Toggle</Action>
             </Button>
            </SoloFrame>
            <Slider Caption="Chase" ID="9" WidgetStyle="Slider">
             <WindowState Visible="True" X="200" Y="10" Width="60" Height="200"/>
             <SliderMode ValueDisplayStyle="Exact">Playback</SliderMode>
             <Playback>
              <Function>2</Function>
             </Playback>
            </Slider>
            <Slider Caption="Par 1" ID="10" WidgetStyle="Knob">
             <WindowState Visible="True" X="260" Y="10" Width="60" Height="60"/>
             <SliderMode ValueDisplayStyle="Exact">Level</SliderMode>
             <Level LowLimit="0" HighLimit="255" Value="0">
              <Channel Fixture="2">0</Channel>
             </Level>
            </Slider>
            <Slider Caption="Spots" ID="11" WidgetStyle="Slider">
             <WindowState Visible="True" X="320" Y="10" Width="60" Height="200"/>
             <SliderMode ValueDisplayStyle="Exact">Level</SliderMode>
             <Level LowLimit="0" HighLimit="255" Value="0">
              <Channel Fixture="0">2</Channel>
              <Channel Fixture="1">2</Channel>
             </Level>
            </Slider>
            <Slider Caption="Grand" ID="12" WidgetStyle="Slider">
             <WindowState Visible="True" X="200" Y="220" Width="60" Height="60"/>
             <SliderMode ValueDisplayStyle="Exact">GrandMaster</SliderMode>
            </Slider>
            <Slider Caption="Sub" ID="13" WidgetStyle="Slider">
             <WindowState Visible="True" X="260" Y="220" Width="60" Height="60"/>
             <SliderMode ValueDisplayStyle="Exact">Submaster</SliderMode>
            </Slider>
           </Frame>
           <Frame Caption="Moves" ID="20">
            <WindowState Visible="True" X="420" Y="100" Width="300" Height="300"/>
            <Multipage PagesNum="2" CurrentPage="0"/>
            <Shortcut Page="0" Name="Pads"/>
            <XYPad Caption="Spots" ID="21" Page="0">
             <WindowState Visible="True" X="10" Y="10" Width="200" Height="200"/>
             <Fixture ID="0" Head="0">
              <Axis ID="X" LowLimit="0" HighLimit="1" Reverse="False"/>
              <Axis ID="Y" LowLimit="0" HighLimit="1" Reverse="False"/>
             </Fixture>
             <Fixture ID="1" Head="0">
              <Axis ID="X" LowLimit="0" HighLimit="1" Reverse="False"/>
              <Axis ID="Y" LowLimit="0" HighLimit="1" Reverse="False"/>
             </Fixture>
             <Pan Position="127"/>
             <Tilt Position="127"/>
            </XYPad>
            <Clock Type="Countdown" Hours="0" Minutes="5" Seconds="30" Caption="Set" ID="22" Page="1">
             <WindowState Visible="True" X="10" Y="10" Width="150" Height="50"/>
            </Clock>
            <Label Caption="Second page" ID="23" Page="1">
             <WindowState Visible="True" X="10" Y="100" Width="150" Height="50"/>
            </Label>
           </Frame>
           <CueList Caption="Show" ID="30">
            <WindowState Visible="True" X="800" Y="10" Width="300" Height="220"/>
            <Chaser>14</Chaser>
            <Next>
             <Key>Space</Key>
            </Next>
           </CueList>
           <SpeedDial Caption="" ID="31">
            <WindowState Visible="True" X="1150" Y="10" Width="200" Height="175"/>
            <Time>1000</Time>
           </SpeedDial>
           <AudioTriggers BarsNumber="5" Caption="Audio" ID="32">
            <WindowState Visible="True" X="1400" Y="10" Width="256" Height="110"/>
           </AudioTriggers>
          </Frame>
          <Properties>
           <Size Width="1920" Height="1080"/>
          </Properties>
         </VirtualConsole>
        </Workspace>
        """;
}
