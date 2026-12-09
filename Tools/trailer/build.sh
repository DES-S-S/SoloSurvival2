set -e
RAW=/mnt/user-data/uploads/SoloSurvival/Recordings/trailer_raw.mp4
cd /home/claude/trailer
mkseg() { # name start end caption
  n=$1; ss=$2; ee=$3; cap=$4; d=$(python3 -c "print(round($ee-$ss,3))"); fo=$(python3 -c "print(round($ee-$ss-0.45,3))")
  ffmpeg -v error -y -ss $ss -t $d -i $RAW -loop 1 -t $d -i $cap -filter_complex \
   "[1:v]format=rgba,fade=t=in:st=0.6:d=0.4:alpha=1,fade=t=out:st=4.4:d=0.5:alpha=1[c];[0:v][c]overlay=0:0:enable='between(t,0.6,4.9)',fade=t=in:st=0:d=0.45,fade=t=out:st=$fo:d=0.45,format=yuv420p[v];[0:a]afade=t=in:st=0:d=0.4,afade=t=out:st=$fo:d=0.45,aformat=sample_rates=48000:channel_layouts=stereo[a]" \
   -map "[v]" -map "[a]" -r 30 -c:v libx264 -preset veryfast -crf 18 -c:a aac -b:a 192k $n.mp4
}
mkcard() { # name png dur
  ffmpeg -v error -y -loop 1 -t $3 -i $2 -f lavfi -t $3 -i anullsrc=r=48000:cl=stereo -vf "fade=t=in:st=0:d=0.6,fade=t=out:st=$(python3 -c "print($3-0.7)"):d=0.7,format=yuv420p" -r 30 -c:v libx264 -preset veryfast -crf 18 -c:a aac -b:a 192k -shortest $1.mp4
}
mkcard s0 card_title.png 4
mkseg s1 0.3 16.5 cap1.png
mkseg s2 25.0 44.5 cap2.png
mkseg s3 45.0 64.5 cap3.png
mkseg s4 84.0 95.0 cap4.png
mkseg s5 95.6 108.0 cap5.png
mkseg s6 115.8 126.8 cap6.png
mkcard s7 card_end.png 5
printf "file '%s'\n" s0.mp4 s1.mp4 s2.mp4 s3.mp4 s4.mp4 s5.mp4 s6.mp4 s7.mp4 > list.txt
ffmpeg -v error -y -f concat -safe 0 -i list.txt -c copy joined.mp4
D=$(ffprobe -v error -show_entries format=duration -of csv=p=0 joined.mp4)
python3 music.py $D
ffmpeg -v error -y -i joined.mp4 -i music.wav -filter_complex "[1:a]volume=0.32,afade=t=out:st=$(python3 -c "print($D-3)"):d=3[m];[0:a][m]amix=inputs=2:duration=first:normalize=0,alimiter=limit=0.95[a]" -map 0:v -map "[a]" -c:v copy -c:a aac -b:a 192k -movflags +faststart SoloSurvival_trailer.mp4
ffprobe -v error -show_entries format=duration,size -of compact SoloSurvival_trailer.mp4
